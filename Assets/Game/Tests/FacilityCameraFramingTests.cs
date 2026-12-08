using LogistiCore.EditorTools;
using LogistiCore.Facility;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The facility camera opens close on the dock face and can zoom out to the whole site. The plot is the backend's and
    /// stays as it is; these tests check the camera framing on the phones the game targets: a 932 × 430 pt safe area and a
    /// 2868 × 1320 px screen with its notch inset, inside the band between the shared top bar and the tab bar.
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

        [Test]
        public void StartView_FillsThePhoneWithTheDockFaceRampsAndWaitingPlaces()
        {
            var points = FacilityCameraFraming.StartPoints(FacilityPlotLayout.Default);
            foreach (var screen in Screens)
            {
                var band = Band(screen);
                var shown = Projected(points, FacilitySceneSetup.StartFocus, FacilitySceneSetup.StartOrthographicSize, screen);
                AssertInside(band, shown, "start view at " + screen);
                var fill = Mathf.Max(shown.height / band.height, shown.width / band.width);
                Assert.Greater(fill, 0.85f, "the dock face, the ramps and the waiting places fill most of the band at " + screen);
            }
        }

        [Test]
        public void StartView_ShowsEveryStarterRampGaugeAnchorAndBothWaitingPlaces()
        {
            var routes = new FacilityYardRoutes(FacilityPlotLayout.Default);
            foreach (var screen in Screens)
            {
                var band = Band(screen);
                for (var r = 0; r < FacilityV3Layout.FixedRamps; r++)
                {
                    foreach (var world in new[] { routes.Door(r), routes.Docked(r), routes.Waiting(r) })
                    {
                        var p = FacilityCameraFraming.ScreenPoint(world, FacilitySceneSetup.StartFocus, FacilitySceneSetup.StartOrthographicSize, 0f, Pitch, Yaw, screen.x, screen.y);
                        Assert.IsTrue(band.Contains(p), "ramp " + (r + 1) + " point " + world + " at " + p + " in " + band);
                    }
                }
            }
        }

        [Test]
        public void StartView_IsCloseUp_AndZoomingOutShowsTheWholeSite()
        {
            Assert.Less(FacilitySceneSetup.MinOrthographicSize, FacilitySceneSetup.StartOrthographicSize);
            Assert.Less(FacilitySceneSetup.StartOrthographicSize, FacilitySceneSetup.MaxOrthographicSize * 0.55f, "the start view is a close-up, not the whole plot");
            Assert.Less(FacilitySceneSetup.StartOrthographicSize, 20f, "closer than day 6a's 24");

            var layout = FacilityPlotLayout.Default;
            var grid = new FacilityGrid(
                FacilitySite.OriginFor(Vector3.zero, layout.CellSize, FacilityV3Layout.GridWidth, FacilityV3Layout.GridHeight),
                layout.CellSize,
                FacilityV3Layout.GridWidth,
                FacilityV3Layout.GridHeight);
            Assert.AreEqual(new Vector2(-46f, -24f), grid.MinXZ, "the scene's site grid");
            var boundsMin = FacilitySceneSetup.CameraBoundsMin(grid);
            var boundsMax = grid.MaxXZ;
            Assert.AreEqual(FacilitySceneSetup.StartFocus, FacilityCameraRig.ClampFocus(FacilitySceneSetup.StartFocus, boundsMin, boundsMax), "the start focus is inside the pan bounds");
            Assert.AreEqual(FacilitySceneSetup.SiteFocus, FacilityCameraRig.ClampFocus(FacilitySceneSetup.SiteFocus, boundsMin, boundsMax), "the whole-site focus is reachable");

            var site = FacilityCameraFraming.SitePoints(layout);
            foreach (var screen in Screens)
            {
                var band = Band(screen);
                var shown = Projected(site, FacilitySceneSetup.SiteFocus, FacilitySceneSetup.MaxOrthographicSize, screen);
                AssertInside(band, shown, "whole site at the farthest zoom at " + screen);
            }
        }

        /// <summary>
        /// The UI's ramp gauges (<see cref="FacilityHudLayout.LayoutGauges"/>) on the real door anchors
        /// (<see cref="FacilityYardRoutes.Door"/>) as the start camera shows them: the starter ramps' gauges always show (a later
        /// ramp's gauge hides while the truck card covers its spot); each shown gauge sits centred right above its own door on the wall below the eaves (never on the
        /// roof), overlaps no other gauge, the all-ramps summary or the truck card, and stays inside the band. With four or
        /// five ramps the farther doors climb towards the top bar; a gauge without room at its door hides (the summary
        /// still counts it), it never moves away from the door, and none overlaps anything.
        /// </summary>
        [Test]
        public void StartView_RampGaugesSitOnTheWallAboveTheirDoors()
        {
            var routes = new FacilityYardRoutes(FacilityPlotLayout.Default);
            foreach (var screen in Screens)
            {
                var safe = new Rect(screen.z, screen.w, screen.x - 2f * screen.z, screen.y - screen.w);
                var m = FacilityHudLayout.Evaluate(screen.x, screen.y, safe);
                var panels = new[] { m.Ramp, m.Card };
                for (var ramps = FacilityV3Layout.FixedRamps; ramps <= FacilityV3Layout.MaxRamps; ramps++)
                {
                    var doors = new Vector3[FacilityV3Layout.MaxRamps];
                    var eaves = new Vector2[FacilityV3Layout.MaxRamps];
                    for (var r = 0; r < ramps; r++)
                    {
                        var door = routes.Door(r);
                        var p = FacilityCameraFraming.ScreenPoint(door, FacilitySceneSetup.StartFocus, FacilitySceneSetup.StartOrthographicSize, 0f, Pitch, Yaw, screen.x, screen.y);
                        doors[r] = new Vector3(p.x, p.y, 1f);
                        var eave = new Vector3(door.x, FacilityStructureModels.WingHeight, door.z + FacilityStructureModels.GaugeAnchorOut);
                        eaves[r] = FacilityCameraFraming.ScreenPoint(eave, FacilitySceneSetup.StartFocus, FacilitySceneSetup.StartOrthographicSize, 0f, Pitch, Yaw, screen.x, screen.y);
                    }

                    var rects = new Rect[FacilityV3Layout.MaxRamps];
                    var shown = new bool[FacilityV3Layout.MaxRamps];
                    var placed = FacilityHudLayout.LayoutGauges(m, doors, ramps, m.GaugeSize, panels, panels.Length, new Rect[panels.Length + FacilityV3Layout.MaxRamps], new int[FacilityV3Layout.MaxRamps], rects, shown);
                    var what = ramps + " ramps at " + screen;
                    for (var r = 0; r < ramps; r++)
                    {
                        if (!shown[r])
                        {
                            // The starter ramps always show. A later ramp's gauge hides only when its spot above its door
                            // is taken (the truck card beyond a small nudge, another gauge) or leaves the band.
                            Assert.GreaterOrEqual(r, FacilityV3Layout.FixedRamps, what + ": the gauge of ramp " + (r + 1) + " shows");
                            var gap = FacilityHudLayout.GaugeGapPoints * m.Point;
                            var spot = new Rect(doors[r].x - m.GaugeSize.x * 0.5f, doors[r].y + gap, m.GaugeSize.x, m.GaugeSize.y);
                            var reach = m.GaugeSize.x * FacilityHudLayout.GaugeNudgeShare;
                            var taken = spot.yMin < m.Frame.yMin || spot.yMax > m.Frame.yMax;
                            foreach (var panel in panels)
                                taken |= spot.Overlaps(panel) && spot.xMax - reach > panel.xMin - 1f && spot.xMin + reach < panel.xMax + 1f;
                            for (var o = 0; o < ramps; o++)
                                taken |= o != r && shown[o] && spot.Overlaps(rects[o]);
                            Assert.IsTrue(taken, what + ": the gauge of ramp " + (r + 1) + " hides only without room at its door");
                            continue;
                        }

                        Assert.IsTrue(ShellFrameLayout.Contains(m.Frame, rects[r]), what + ": gauge " + (r + 1) + " inside the band");
                        foreach (var panel in panels)
                            Assert.IsFalse(rects[r].Overlaps(panel), what + ": gauge " + (r + 1) + " over a HUD panel");
                        for (var o = 0; o < r; o++)
                        {
                            if (shown[o])
                                Assert.IsFalse(rects[r].Overlaps(rects[o]), what + ": gauges " + (o + 1) + " and " + (r + 1) + " overlap");
                        }

                        if (r < 3)
                        {
                            Assert.GreaterOrEqual(rects[r].yMin, doors[r].y, what + ": gauge " + (r + 1) + " above its door");
                            Assert.LessOrEqual(rects[r].yMax, eaves[r].y, what + ": gauge " + (r + 1) + " on the wall, under the eaves, not on the roof");
                        }

                        // Anchored to its own door: over it (at most a small nudge off the truck card), never stacked.
                        Assert.LessOrEqual(Mathf.Abs(doors[r].x - rects[r].center.x), m.GaugeSize.x * FacilityHudLayout.GaugeNudgeShare + 0.01f, what + ": gauge " + (r + 1) + " over its own door");
                        Assert.AreEqual(doors[r].y + FacilityHudLayout.GaugeGapPoints * m.Point, rects[r].yMin, 0.01f, what + ": gauge " + (r + 1) + " just above its door");
                    }

                    Assert.GreaterOrEqual(placed, FacilityV3Layout.FixedRamps, what);
                }
            }
        }

        [Test]
        public void Fit_CentresThePointsInTheBand()
        {
            var points = FacilityCameraFraming.StartPoints(FacilityPlotLayout.Default);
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
