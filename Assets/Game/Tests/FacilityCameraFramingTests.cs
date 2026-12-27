using LogistiCore.EditorTools;
using LogistiCore.Facility;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The facility camera opens on the ramps, the gate and the main road (<see cref="FacilityOpeningView"/>) and can zoom out
    /// to the whole site. The plot is the backend's and stays as it is; these tests check the camera framing on the phones
    /// the game targets, with their notch insets, against the panels on the screen.
    /// </summary>
    public class FacilityCameraFramingTests
    {
        const float Pitch = FacilitySceneSetup.CameraPitch;
        const float Yaw = FacilitySceneSetup.CameraYaw;

        /// <summary>Screen width and height, then the safe area's left inset and bottom inset (right inset = left).</summary>
        static readonly Vector4[] Screens =
        {
            new Vector4(932f, 430f, 0f, 0f),
            new Vector4(2868f, 1320f, 177f, 63f)
        };

        static Rect Band(Vector4 screen)
        {
            var safe = new Rect(screen.z, screen.w, screen.x - 2f * screen.z, screen.y - screen.w);
            return ShellFrameLayout.Frame(screen.x, screen.y, safe);
        }

        static Rect Projected(Vector3[] points, Vector2 focus, float size, Vector4 screen)
        {
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            for (var i = 0; i < points.Length; i++)
            {
                var p = FacilityCameraFraming.ScreenPoint(points[i], focus, size, 0f, Pitch, Yaw, screen.x, screen.y);
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }

            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        static void AssertInside(Rect band, Rect shown, string what)
        {
            Assert.GreaterOrEqual(shown.xMin, band.xMin - 0.5f, what + " left of the band " + shown + " in " + band);
            Assert.LessOrEqual(shown.xMax, band.xMax + 0.5f, what + " right of the band " + shown + " in " + band);
            Assert.GreaterOrEqual(shown.yMin, band.yMin - 0.5f, what + " under the tab bar " + shown + " in " + band);
            Assert.LessOrEqual(shown.yMax, band.yMax + 0.5f, what + " under the top bar " + shown + " in " + band);
        }

        [Test]
        public void GroundUnder_InvertsTheViewOffsetOfGroundPoints()
        {
            var ground = new Vector3(13f, 0f, -7f);
            var view = FacilityCameraFraming.ViewOffset(ground, Vector2.zero, 0f, Pitch, Yaw);
            var back = FacilityCameraFraming.GroundUnder(view, Pitch, Yaw);
            Assert.AreEqual(ground.x, back.x, 1e-3f);
            Assert.AreEqual(ground.z, back.y, 1e-3f);

            // Height lifts a point straight up the screen by cos(pitch) per metre.
            var lifted = FacilityCameraFraming.ViewOffset(ground + Vector3.up * 2f, Vector2.zero, 0f, Pitch, Yaw);
            Assert.AreEqual(view.x, lifted.x, 1e-4f);
            Assert.AreEqual(view.y + 2f * Mathf.Cos(Pitch * Mathf.Deg2Rad), lifted.y, 1e-4f);
        }

        [Test]
        public void ViewOffset_MatchesTheRigsGroundOffset()
        {
            // A screen offset the rig pans by moves the ground under it by GroundOffset; the view offset of that ground
            // point is the screen offset in world units.
            const float size = 18f;
            const float height = 430f;
            var screenOffset = new Vector2(120f, -75f);
            var ground = FacilityCameraRig.GroundOffset(screenOffset, size, height, Pitch, Yaw);
            var view = FacilityCameraFraming.ViewOffset(new Vector3(ground.x, 0f, ground.y), Vector2.zero, 0f, Pitch, Yaw);
            var unitsPerPixel = size * 2f / height;
            Assert.AreEqual(screenOffset.x * unitsPerPixel, view.x, 1e-3f);
            Assert.AreEqual(screenOffset.y * unitsPerPixel, view.y, 1e-3f);
        }

        /// <summary>
        /// The screens the opening view is checked on, phones from 16:9 to 20:9 and tablets: width, height, the safe area's
        /// left inset (right the same) and bottom inset. The notched phones are the hard case. The last ones are tablets
        /// (<see cref="TabletDpi"/>): their density caps the panels' size (<see cref="UiScale"/>).
        /// </summary>
        static readonly Vector4[] OpeningScreens =
        {
            new Vector4(844f, 390f, 0f, 0f),
            new Vector4(844f, 390f, 47f, 21f),
            new Vector4(932f, 430f, 0f, 0f),
            new Vector4(2868f, 1320f, 177f, 63f),
            new Vector4(1920f, 1080f, 0f, 0f),
            new Vector4(2400f, 1080f, 100f, 0f),
            new Vector4(1334f, 750f, 0f, 0f),
            new Vector4(2048f, 1536f, 0f, 0f),
            new Vector4(2360f, 1640f, 0f, 40f),
            new Vector4(2560f, 1600f, 0f, 0f)
        };

        /// <summary>The density the tablets are checked with, dots per inch; phones have no cap at their size.</summary>
        const float TabletDpi = 264f;

        static float Density(Vector4 screen)
        {
            return screen.x / screen.y < 1.7f ? TabletDpi : 0f;
        }

        [TearDown]
        public void ForgetTheDensity()
        {
            UiScale.TestDpi = 0f;
        }

        static Rect Safe(Vector4 screen)
        {
            return new Rect(screen.z, screen.w, screen.x - 2f * screen.z, screen.y - screen.w);
        }

        static void Opening(Vector4 screen, int ramps, FacilityYardRoutes routes, out Vector2 focus, out float size)
        {
            Assert.IsTrue(FacilityOpeningView.TryEvaluate(screen.x, screen.y, Safe(screen), ramps, routes, Pitch, Yaw, out focus, out size), ramps + " ramps at " + screen);
        }

        static Vector2 Shown(Vector3 world, Vector2 focus, float size, Vector4 screen)
        {
            return FacilityCameraFraming.ScreenPoint(world, focus, size, 0f, Pitch, Yaw, screen.x, screen.y);
        }

        static Rect ShownBox(FacilityYardRoutes routes, FacilityYardBox box, float height, Vector2 focus, float size, Vector4 screen)
        {
            box.Corners(out var a, out var b, out var c, out var d);
            var points = new Vector3[8];
            var corners = new[] { a, b, c, d };
            for (var i = 0; i < 4; i++)
            {
                points[i] = routes.ToWorld(corners[i]);
                points[i + 4] = routes.ToWorld(corners[i], height);
            }

            return Projected(points, focus, size, screen);
        }

        [Test]
        public void OpeningView_ShowsTheTruckAtTheGate_AndTheBoothClearOfTheTabBar()
        {
            var routes = new FacilityYardRoutes(FacilityPlotLayout.Default);
            FacilityOpeningView.GateTruck(routes, out var root, out var heading);
            foreach (var screen in OpeningScreens)
            {
                UiScale.TestDpi = Density(screen);
                var safe = Safe(screen);
                var tab = AppTabBarLayout.Evaluate(screen.x, screen.y, safe).Bar;
                for (var ramps = FacilityV3Layout.FixedRamps; ramps <= FacilityV3Layout.MaxRamps; ramps++)
                {
                    var what = ramps + " ramps at " + screen;
                    Opening(screen, ramps, routes, out var focus, out var size);
                    var truck = ShownBox(routes, FacilityYardBox.Truck(root, heading), FacilityCameraFraming.TruckHeight, focus, size, screen);
                    Assert.GreaterOrEqual(truck.xMin, safe.xMin + 1f, what + ": the truck at the gate is whole, right of the notch");
                    Assert.GreaterOrEqual(truck.yMin, safe.yMin - 0.5f, what + ": and above the screen's bottom edge");

                    var booth = ShownBox(routes, FacilityYardScenery.Box(FacilityYardScenery.BoothIndex, routes.Layout.CellSize), FacilityModelKit.BoothHeight, focus, size, screen);
                    Assert.IsFalse(booth.Overlaps(tab), what + ": the booth " + booth + " and the tab bar " + tab);

                    // The road beside the gate: its near edge north of the connector is on the screen too.
                    var road = Shown(routes.ToWorld(new Vector2(routes.RoadX, routes.EntryLaneY - FacilityYardRoutes.TruckLaneOffset)), focus, size, screen);
                    Assert.Greater(road.x, safe.xMin, what + ": the main road beside the gate");
                    Assert.Greater(road.y, 0f, what);
                }
            }
        }

        [Test]
        public void OpeningView_ShowsEveryRampsLabelAboveItsDoor_ClearOfThePanels()
        {
            var routes = new FacilityYardRoutes(FacilityPlotLayout.Default);
            foreach (var screen in OpeningScreens)
            {
                UiScale.TestDpi = Density(screen);
                var m = FacilityHudLayout.Evaluate(screen.x, screen.y, Safe(screen));
                var summary = new Rect(m.Ramp.xMin, m.Ramp.yMin, Mathf.Min(m.Ramp.width, FacilityOpeningView.SummaryPoints * m.Point), m.Ramp.height);
                var panels = new[] { summary, m.CardEmpty, AppTabBarLayout.Evaluate(screen.x, screen.y, Safe(screen)).Bar };
                for (var ramps = FacilityV3Layout.FixedRamps; ramps <= FacilityV3Layout.MaxRamps; ramps++)
                {
                    var what = ramps + " ramps at " + screen;
                    Opening(screen, ramps, routes, out var focus, out var size);
                    var doors = new Vector3[FacilityV3Layout.MaxRamps];
                    var widths = new float[FacilityV3Layout.MaxRamps];
                    for (var r = 0; r < ramps; r++)
                    {
                        var p = Shown(routes.Door(r), focus, size, screen);
                        doors[r] = new Vector3(p.x, p.y, 1f);
                        widths[r] = FacilityOpeningView.LabelHalfPoints * 2f * m.Point;
                    }

                    var rects = new Rect[FacilityV3Layout.MaxRamps];
                    var shown = new bool[FacilityV3Layout.MaxRamps];
                    var placed = FacilityHudLayout.LayoutGauges(m, doors, ramps, m.GaugeSize, panels, panels.Length, new Rect[panels.Length + FacilityV3Layout.MaxRamps], new int[FacilityV3Layout.MaxRamps], rects, shown, null, widths);
                    Assert.AreEqual(ramps, placed, what + ": every ramp has its label, also while all say the longest line");
                    for (var r = 0; r < ramps; r++)
                    {
                        Assert.AreEqual(doors[r].x, rects[r].center.x, 0.6f, what + ": label " + (r + 1) + " centred over its door");
                        Assert.AreEqual(doors[r].y + FacilityHudLayout.GaugeGapPoints * m.Point, rects[r].yMin, 0.01f, what + ": label " + (r + 1) + " just above its door");
                        foreach (var panel in panels)
                            Assert.IsFalse(rects[r].Overlaps(panel), what + ": label " + (r + 1) + " over a panel");
                        for (var o = 0; o < r; o++)
                            Assert.IsFalse(rects[r].Overlaps(rects[o]), what + ": labels " + (o + 1) + " " + rects[o] + " and " + (r + 1) + " " + rects[r] + " overlap");

                        Assert.IsTrue(ShellFrameLayout.Contains(m.Frame, rects[r]), what + ": label " + (r + 1) + " between the top bar and the tab bar");
                        var safe = Safe(screen);
                        Assert.IsTrue(
                            rects[r].xMin >= safe.xMin && rects[r].xMax <= safe.xMax && rects[r].yMin >= safe.yMin && rects[r].yMax <= safe.yMax,
                            what + ": label " + (r + 1) + " " + rects[r] + " inside the safe area " + safe);

                        // Over its door the label is on the wall, under the eaves; its ends may reach past them (the wall
                        // runs across the screen at an angle).
                        var door = routes.Door(r);
                        var eave = Shown(new Vector3(door.x, FacilityStructureModels.WingHeight, door.z + FacilityStructureModels.GaugeAnchorOut), focus, size, screen);
                        Assert.LessOrEqual(rects[r].yMax, eave.y, what + ": label " + (r + 1) + " on the wall over its door, not on the roof");
                    }

                    // A truck standing at the last ramp is on the screen up to its cab.
                    var cab = Shown(routes.ToWorld(routes.ParkedRoot(FacilityYardRoutes.BayPlace(ramps - 1)) + new Vector2(FacilityYardRoutes.HalfWidth, FacilityYardRoutes.FrontOverhang)), focus, size, screen);
                    Assert.LessOrEqual(cab.x, Safe(screen).xMax, what + ": the last ramp's truck");
                }
            }
        }

        [Test]
        public void OpeningView_KeepsTheTurningAreaOutFromBehindTheShipmentCard()
        {
            var routes = new FacilityYardRoutes(FacilityPlotLayout.Default);
            foreach (var screen in OpeningScreens)
            {
                UiScale.TestDpi = Density(screen);
                var card = FacilityHudLayout.Evaluate(screen.x, screen.y, Safe(screen)).CardEmpty;
                for (var ramps = FacilityV3Layout.FixedRamps; ramps <= FacilityV3Layout.MaxRamps; ramps++)
                {
                    Opening(screen, ramps, routes, out var focus, out var size);
                    var middle = new Vector2(FacilityYardRoutes.TurnX(ramps), (routes.EntryLaneY + routes.ExitLaneY) * 0.5f);
                    for (var degrees = -90; degrees <= 90; degrees += 5)
                    {
                        var a = degrees * Mathf.Deg2Rad;
                        var p = Shown(routes.ToWorld(middle + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * FacilityYardRoutes.TurnRadius), focus, size, screen);
                        Assert.IsFalse(card.Contains(p), ramps + " ramps at " + screen + ": the turning area's line at " + p + " behind " + card);
                    }
                }
            }
        }

        [Test]
        public void OpeningView_StaysCloseEnoughToRead()
        {
            var routes = new FacilityYardRoutes(FacilityPlotLayout.Default);
            foreach (var screen in OpeningScreens)
            {
                UiScale.TestDpi = Density(screen);
                var point = FacilityHudLayout.Evaluate(screen.x, screen.y, Safe(screen)).Point;
                var last = 0f;
                for (var ramps = FacilityV3Layout.FixedRamps; ramps <= FacilityV3Layout.MaxRamps; ramps++)
                {
                    var what = ramps + " ramps at " + screen;
                    Opening(screen, ramps, routes, out var focus, out var size);
                    Assert.Greater(size, FacilitySceneSetup.MinOrthographicSize, what);
                    Assert.Less(size, FacilitySceneSetup.MaxOrthographicSize * 0.8f, what + ": nearer than the whole site");
                    Assert.GreaterOrEqual(size, last - 0.01f, what + ": another ramp never brings the camera closer");
                    last = size;

                    // A standing truck from its rear to its cab's front, in points: 111 before 24 December with two ramps.
                    var box = ShownBox(routes, FacilityYardBox.Truck(routes.ParkedRoot(FacilityYardRoutes.BayPlace(0)), Vector2.up), 0f, focus, size, screen);
                    Assert.GreaterOrEqual(box.width / point, ramps == FacilityV3Layout.FixedRamps ? 85f : 70f, what + ": a truck stays readable");
                }
            }
        }

        [Test]
        public void OpeningView_ZoomingOutShowsTheWholeSite()
        {
            Assert.Less(FacilitySceneSetup.MinOrthographicSize, FacilitySceneSetup.StartOrthographicSize);

            var layout = FacilityPlotLayout.Default;
            var grid = new FacilityGrid(
                FacilitySite.OriginFor(Vector3.zero, layout.CellSize, FacilityV3Layout.GridWidth, FacilityV3Layout.GridHeight),
                layout.CellSize,
                FacilityV3Layout.GridWidth,
                FacilityV3Layout.GridHeight);
            Assert.AreEqual(new Vector2(-46f, -24f), grid.MinXZ, "the scene's site grid");
            var boundsMin = FacilitySceneSetup.CameraBoundsMin(grid);
            var boundsMax = grid.MaxXZ;
            Assert.AreEqual(FacilitySceneSetup.SiteFocus, FacilityCameraRig.ClampFocus(FacilitySceneSetup.SiteFocus, boundsMin, boundsMax), "the whole-site focus is reachable");
            var routes = new FacilityYardRoutes(layout);
            foreach (var screen in OpeningScreens)
            {
                UiScale.TestDpi = Density(screen);
                for (var ramps = FacilityV3Layout.FixedRamps; ramps <= FacilityV3Layout.MaxRamps; ramps++)
                {
                    Opening(screen, ramps, routes, out var focus, out _);
                    Assert.AreEqual(focus, FacilityCameraRig.ClampFocus(focus, boundsMin, boundsMax), "the opening focus is inside the pan bounds: " + ramps + " ramps at " + screen);
                }
            }

            var site = FacilityCameraFraming.SitePoints(layout);
            foreach (var screen in Screens)
            {
                var band = Band(screen);
                var shown = Projected(site, FacilitySceneSetup.SiteFocus, FacilitySceneSetup.MaxOrthographicSize, screen);
                AssertInside(band, shown, "whole site at the farthest zoom at " + screen);
            }
        }

        [Test]
        public void Fit_CentresThePointsInTheBand()
        {
            var points = FacilityCameraFraming.SitePoints(FacilityPlotLayout.Default);
            FacilityCameraFraming.Fit(points, 0f, Pitch, Yaw, FacilityCameraFraming.DesignAspect, 1f, out var focus, out var size);
            var screen = new Vector4(FacilityCameraFraming.DesignAspect * 1000f, 1000f, 0f, 0f);
            var shown = Projected(points, focus, size, screen);
            var band = Rect.MinMaxRect(
                FacilityCameraFraming.BandLeft * screen.x,
                FacilityCameraFraming.BandBottom * screen.y,
                FacilityCameraFraming.BandRight * screen.x,
                FacilityCameraFraming.BandTop * screen.y);
            Assert.AreEqual(band.center.x, shown.center.x, 0.5f);
            Assert.AreEqual(band.center.y, shown.center.y, 0.5f);
            Assert.That(Mathf.Max(shown.height - band.height, shown.width - band.width), Is.EqualTo(0f).Within(0.5f), "fill 1 touches the band along the tighter axis");
        }
    }
}
