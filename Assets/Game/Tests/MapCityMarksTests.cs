using System;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UI;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Visual identity step 6: the world map's look. City dots say something (the player's warehouse, open jobs,
    /// nothing) from the stores only; names have no plate; the selected city wears two rings, the outer one
    /// spreading once; names never sit under the tab bar or the status chip; the camera keeps a selected city
    /// beside the open panel by sliding, never zooming; no transport control while road is the only mode; no
    /// status line while operations are unconfigured.
    /// </summary>
    public sealed class MapCityMarksTests
    {
        const string ScenePath = "Assets/Game/Scenes/WorldMapVerticalSlice.unity";

        static readonly Vector2[] Screens =
        {
            new Vector2(844f, 390f),
            new Vector2(1920f, 1080f),
            new Vector2(2532f, 1170f)
        };

        static readonly Rect[] Safes =
        {
            new Rect(47f, 21f, 750f, 369f),
            new Rect(0f, 0f, 1920f, 1080f),
            new Rect(141f, 63f, 2250f, 1107f)
        };

        sealed class MemoryPreferences : IFacilityEffectsPreferences
        {
            public bool Has;
            public int Value;

            public bool TryRead(out int value)
            {
                value = Value;
                return Has;
            }

            public void Write(int value)
            {
                Has = true;
                Value = value;
            }

            public void Clear()
            {
                Has = false;
            }
        }

        [TearDown]
        public void TearDown()
        {
            DevBuild.OverrideForTests = null;
            MapTransportMenu.LiveModesForTests = null;
            MapOperationStrip.ClearOverride();
            MapJobsStore.ClearOverride();
            MapWarehouseStore.ClearOverride();
            MapDispatchDemo.End();
            MapDispatch.ResetForTests();
            AppNavigation.BlockSceneLoad = false;
            AppNavigation.SceneAvailableOverride = null;
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
        }

        // --- pure rules ---------------------------------------------------------------------------------------------

        [Test]
        public void Marks_WarehouseWinsOverJobs_AndOnlyTheWarehouseIsAmber()
        {
            Assert.AreEqual(MapCityMark.Warehouse, MapCityMarks.Of(true, true));
            Assert.AreEqual(MapCityMark.Warehouse, MapCityMarks.Of(true, false));
            Assert.AreEqual(MapCityMark.Jobs, MapCityMarks.Of(false, true));
            Assert.AreEqual(MapCityMark.Quiet, MapCityMarks.Of(false, false));
            // Ş10: the warehouse and open jobs still win over a locked city (an older offer may leave it).
            Assert.AreEqual(MapCityMark.Locked, MapCityMarks.Of(false, false, true));
            Assert.AreEqual(MapCityMark.Jobs, MapCityMarks.Of(false, true, true));
            Assert.AreEqual(MapCityMark.Warehouse, MapCityMarks.Of(true, false, true));
            Assert.Less(MapCityMarks.Points(MapCityMark.Locked), MapCityMarks.Points(MapCityMark.Quiet));
            Assert.Less(MapCityMarks.ColorOf(MapCityMark.Locked).a, MapCityMarks.ColorOf(MapCityMark.Quiet).a);

            Assert.Less(MapCityMarks.Points(MapCityMark.Quiet), MapCityMarks.Points(MapCityMark.Jobs));
            Assert.Less(MapCityMarks.Points(MapCityMark.Jobs), MapCityMarks.Points(MapCityMark.Warehouse));

            // Art guide section 2: amber is rewards and the primary button; on the map, only the player's own warehouse.
            Assert.AreEqual(MapHudPalette.Amber, MapCityMarks.ColorOf(MapCityMark.Warehouse));
            Assert.AreNotEqual(MapHudPalette.Amber, MapCityMarks.ColorOf(MapCityMark.Jobs));
            Assert.AreNotEqual(MapHudPalette.Amber, MapCityMarks.ColorOf(MapCityMark.Quiet));
            Assert.AreNotEqual(MapHudPalette.Amber, MapCityMarks.Ring);
            // A city with jobs is light blue and full; a quiet one is dimmer and see-through.
            Assert.Greater(MapCityMarks.Jobs.b, MapCityMarks.Jobs.r);
            Assert.AreEqual(1f, MapCityMarks.Jobs.a);
            Assert.Less(MapCityMarks.Quiet.a, 1f);
            Assert.Less(MapCityMarks.Quiet.g, MapCityMarks.Jobs.g);
            // The warehouse mark also differs by shape, not by colour alone.
            Assert.AreNotSame(MapCityMarks.Disc(), MapCityMarks.Diamond());
        }

        [Test]
        public void Spread_LeavesTheInnerRingOnce_AndRestsAfterFourTenthsOfASecond()
        {
            Assert.AreEqual(0.4f, MapCityMarks.SpreadSeconds, 0.0001f);
            MapCityMarks.Spread(0f, false, out var size, out var alpha);
            Assert.AreEqual(MapCityMarks.InnerRingPoints / MapCityMarks.OuterRingPoints, size, 0.0001f, "it starts on the inner ring");
            Assert.AreEqual(1f, alpha, 0.0001f);

            var last = size;
            for (var t = 0.05f; t <= 0.4001f; t += 0.05f)
            {
                MapCityMarks.Spread(t, false, out size, out alpha);
                Assert.GreaterOrEqual(size, last, "it only grows");
                last = size;
            }

            MapCityMarks.Spread(MapCityMarks.SpreadSeconds, false, out size, out alpha);
            Assert.AreEqual(1f, size, 0.0001f);
            Assert.AreEqual(MapCityMarks.OuterRingAlpha, alpha, 0.0001f);
            MapCityMarks.Spread(5f, false, out size, out alpha);
            Assert.AreEqual(1f, size, 0.0001f, "it stays: nothing pulses afterwards");
            Assert.AreEqual(MapCityMarks.OuterRingAlpha, alpha, 0.0001f);

            MapCityMarks.Spread(0f, true, out size, out alpha);
            Assert.AreEqual(1f, size, 0.0001f, "effects Low: in place at once");
            Assert.AreEqual(MapCityMarks.OuterRingAlpha, alpha, 0.0001f);
            // Thin rings: under 2 pt each.
            Assert.Less(MapCityMarks.InnerLinePoints, 2f);
            Assert.Less(MapCityMarks.OuterLinePoints, 2f);
        }

        [Test]
        public void TouchTarget_IsAtLeastFortyFourPointsAroundTheDot_AtEverySize()
        {
            var heights = new[] { 390f, 430f, 1080f, 1170f, 1320f };
            for (var i = 0; i < heights.Length; i++)
            {
                var point = UiScale.Screen(heights[i]);
                var radius = MapCityMarks.HitRadiusPixels(heights[i]);
                Assert.GreaterOrEqual(radius * 2f, UiMetrics.MinTouch * point, heights[i] + ": a full touch target");
                Assert.GreaterOrEqual(radius, MapMarkerLod.MarkerHitPixels, heights[i] + ": never smaller than it was");
                // The dot is far smaller than its touch target, whatever it says.
                Assert.Less(MapCityMarks.Points(MapCityMark.Warehouse) * point, radius);
            }

            Assert.GreaterOrEqual(UiMetrics.MinTouch, 44f);
        }

        [Test]
        public void Camera_SlidesTheLeastToKeepACityInTheWindow_AndNeverChangesTheZoom()
        {
            const float width = 844f;
            const float height = 390f;
            const float size = 9.9f;
            var center = new Vector2(61.7f, 74.4f);
            var units = MapMarkerLod.UnitsPerPixel(size, height);
            var window = new Rect(60f, 70f, 440f, 250f);

            // Already inside: the camera does not move.
            var inside = center + new Vector2(-40f * units, 10f * units);
            Assert.AreEqual(center, MapCameraRig.CenterKeeping(inside, center, size, width, height, window));

            // Right of the window (under the open panel): the camera slides right until the city is on the window's edge.
            var east = center + new Vector2(300f * units, 0f);
            var moved = MapCameraRig.CenterKeeping(east, center, size, width, height, window);
            Assert.Greater(moved.x, center.x);
            Assert.AreEqual(center.y, moved.y, 0.0001f, "only as far as it must");
            var screen = MapMarkerLod.ToScreen(east, moved, units, width, height);
            Assert.AreEqual(window.xMax, screen.x, 0.01f);

            // Under the tab bar: up into the window.
            var south = center + new Vector2(0f, -180f * units);
            moved = MapCameraRig.CenterKeeping(south, center, size, width, height, window);
            screen = MapMarkerLod.ToScreen(south, moved, units, width, height);
            Assert.AreEqual(window.yMin, screen.y, 0.01f);
            Assert.AreEqual(center.x, moved.x, 0.0001f);

            // A degenerate window changes nothing.
            Assert.AreEqual(center, MapCameraRig.CenterKeeping(east, center, size, width, height, new Rect()));
        }

        [Test]
        public void CityWindow_IsTheMapBesideThePanel_AboveTheTabBar_WithRoomForTheName()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                var w = Screens[s].x;
                var h = Screens[s].y;
                var point = UiScale.Screen(h);
                var viewport = new Rect(Safes[s].xMin, Safes[s].yMin, Safes[s].width, Safes[s].height - 50f * point);
                var panel = new Rect(viewport.xMax - 300f * point, viewport.yMin, 300f * point, viewport.height);
                var bar = new Rect(w * 0.3f, viewport.yMin + 8f * point, w * 0.4f, 48f * point);
                var window = MapCommandShell.CityWindow(viewport, panel, w, h, bar);
                var label = w + "x" + h;
                Assert.Greater(window.width, 1f, label);
                Assert.Greater(window.height, 1f, label);
                Assert.LessOrEqual(window.xMax, panel.xMin - MapCommandShell.CityNameRoomPoints * point, label + " clear of the panel, with room for the name");
                Assert.GreaterOrEqual(window.yMin, bar.yMax, label + " above the tab bar");
                Assert.GreaterOrEqual(window.xMin, viewport.xMin, label);
                Assert.LessOrEqual(window.yMax, viewport.yMax - MapMarkerLayer.SelectedName.Line * point, label + " room for the name above the rings");
            }
        }

        [Test]
        public void Names_TakeADiagonal_OnlyWhenTheFourSidesAreTaken_UnderTheSameRules()
        {
            // City 0 with a neighbour's dot on each of its four sides, placed so the upper right stays free.
            var screen = new[]
            {
                new Vector2(200f, 200f), new Vector2(175f, 226f), new Vector2(262f, 190f), new Vector2(164f, 200f), new Vector2(200f, 186f)
            };
            const int count = 5;
            var eligible = new[] { true, true, true, true, true };
            var half = new Vector2[count];
            var reach = new float[count];
            for (var i = 0; i < count; i++)
            {
                half[i] = new Vector2(30f, 8f);
                reach[i] = 6f;
            }

            var order = new[] { 0, 1, 2, 3, 4 };
            var viewport = new Rect(0f, 0f, 844f, 390f);
            const float clear = 6.25f;
            var side = new[] { -1, -1, -1, -1, -1 };
            var open = new bool[count];
            var center = new Vector2[count];
            MapCityLabelLod.Place(count, screen, eligible, half, -1, order, viewport, side, open, center, null, 0, clear, reach);

            Assert.IsTrue(open[0], "the boxed-in city still gets its name");
            Assert.GreaterOrEqual(side[0], 4, "on a diagonal");
            Assert.Less(side[0], MapCityLabelLod.SideCount);
            Assert.AreEqual(MapCityLabelLod.Anchor(screen[0], half[0], side[0], reach[0], reach[0]), center[0]);
            var name = new Rect(center[0].x - half[0].x, center[0].y - half[0].y, half[0].x * 2f, half[0].y * 2f);
            for (var i = 1; i < count; i++)
                Assert.IsFalse(Hits(name, screen[i], clear), "the name covers no other city's dot (" + i + ")");
            for (var i = 1; i < count; i++)
            {
                if (open[i])
                    Assert.IsFalse(MapCityLabelLod.Overlap(center[0], half[0], center[i], half[i]), "names never overlap (" + i + ")");
            }

            // Its own dot stays uncovered too: the name's corner is a reach away.
            Assert.IsFalse(Hits(name, screen[0], reach[0] * 0.99f));

            // An obstacle on that diagonal (a control, the tab bar) is still an obstacle: no name there.
            var blocked = new[] { name };
            side = new[] { -1, -1, -1, -1, -1 };
            MapCityLabelLod.Place(count, screen, eligible, half, -1, order, viewport, side, open, center, blocked, 1, clear, reach);
            if (open[0])
                Assert.IsFalse(MapCityLabelLod.HitsObstacle(center[0], half[0], blocked[0]));

            // With a free side the name takes the side, as before: the diagonal is the last choice.
            screen[1] = new Vector2(20f, 380f);
            side = new[] { -1, -1, -1, -1, -1 };
            MapCityLabelLod.Place(count, screen, eligible, half, -1, order, viewport, side, open, center, null, 0, clear, reach);
            Assert.IsTrue(open[0]);
            Assert.AreEqual(0, side[0], "above its dot");

            // The old plates (no reach given) keep their four sides.
            side = new[] { -1, -1, -1, -1, -1 };
            MapCityLabelLod.Place(count, screen, eligible, half, -1, order, viewport, side, open, center, null, 0);
            for (var i = 0; i < count; i++)
                Assert.Less(side[i], 4, "old plates: four sides only");
        }

        // --- the map scene ------------------------------------------------------------------------------------------

        [Test]
        public void Dots_SayWarehouseJobsOrNothing_FromTheStoresOnly()
        {
            WithMapScene((shell, bar, layer, camera, canvas) =>
            {
                Pose(shell, bar, layer, camera, canvas, 0);
                var ankara = layer.IndexOfCity("ankara");
                var izmir = layer.IndexOfCity("izmir");
                Assert.GreaterOrEqual(ankara, 0);
                Assert.GreaterOrEqual(izmir, 0);

                // Nothing read: every city is a quiet dot. No halo, nothing amber.
                Assert.AreEqual(MapCityMark.Quiet, layer.MarkOf("ankara"));
                Assert.AreEqual(MapCityMark.Quiet, layer.MarkOf("izmir"));
                Assert.IsFalse(layer.HaloOf(ankara).enabled);
                AssertDot(layer, camera, ankara, MapCityMark.Quiet, 390f);

                // Open jobs leave Ankara (the jobs read): a light blue, full dot there and nowhere else.
                Fb12OfferFixture.Show(Fb12OfferFixture.AnkaraOffers());
                layer.ApplyViewport(844, 390, true);
                Assert.AreEqual(MapCityMark.Jobs, layer.MarkOf("ankara"));
                Assert.AreEqual(MapCityMark.Quiet, layer.MarkOf("izmir"), "a city the jobs only go to stays quiet");
                AssertDot(layer, camera, ankara, MapCityMark.Jobs, 390f);
                Assert.AreSame(MapCityMarks.Disc(), layer.DotOf(ankara).sprite);
                Assert.IsFalse(layer.HaloOf(ankara).enabled);

                // The player's warehouse is in Ankara (the warehouse read): the amber mark with a soft halo.
                Fb12OfferFixture.ShowAnkaraWarehouse();
                layer.ApplyViewport(844, 390, true);
                Assert.AreEqual(MapCityMark.Warehouse, layer.MarkOf("ankara"));
                AssertDot(layer, camera, ankara, MapCityMark.Warehouse, 390f);
                Assert.AreSame(MapCityMarks.Diamond(), layer.DotOf(ankara).sprite);
                Assert.IsTrue(layer.HaloOf(ankara).enabled, "a soft halo on the warehouse city");
                Assert.AreEqual(MapHudPalette.Amber.r, layer.HaloOf(ankara).color.r, 0.001f);
                Assert.Less(layer.HaloOf(ankara).color.a, 0.5f, "soft");
                Assert.IsFalse(layer.HaloOf(izmir).enabled, "and on no other city");
                Assert.AreEqual(MapCityMark.Quiet, layer.MarkOf("izmir"));

                // The reads go away: the marks go with them. The client keeps no belief of its own.
                MapJobsStore.ClearOverride();
                MapWarehouseStore.ClearOverride();
                layer.ApplyViewport(844, 390, true);
                Assert.AreEqual(MapCityMark.Quiet, layer.MarkOf("ankara"));
                Assert.IsFalse(layer.HaloOf(ankara).enabled);
            });
        }

        /// <summary>
        /// Akış 7: the headquarters screen asks the map to light the selected city's two free neighbours (ids from the
        /// backend's preview). Exactly those two get a larger cyan dot and a soft cyan halo, by new or old id; clearing
        /// it brings every dot back; the warehouse keeps its amber.
        /// </summary>
        [Test]
        public void Dots_TheHeadquartersPreviewLightsExactlyItsTwoCities()
        {
            WithMapScene((shell, bar, layer, camera, canvas) =>
            {
                Pose(shell, bar, layer, camera, canvas, 0);
                var ankara = layer.IndexOfCity("ankara");
                var izmir = layer.IndexOfCity("izmir");
                Assert.GreaterOrEqual(ankara, 0);
                Assert.GreaterOrEqual(izmir, 0);
                var before = layer.DotOf(izmir).color;

                layer.SetPreview("tr-06-ankara", "tr-35-izmir");
                layer.ApplyViewport(844, 390, false);
                var lit = 0;
                for (var i = 0; i < layer.MarkerCount; i++)
                {
                    if (layer.Previewed(i))
                        lit++;
                }

                Assert.AreEqual(2, lit, "exactly the two (the scene's old ids match the backend's)");
                Assert.IsTrue(layer.Previewed(ankara));
                Assert.IsTrue(layer.Previewed(izmir));
                foreach (var index in new[] { ankara, izmir })
                {
                    var dot = layer.DotOf(index);
                    if (!dot.enabled)
                        continue;
                    Assert.AreEqual(MapCityMarks.Preview.r, dot.color.r, 0.001f, "cyan");
                    Assert.AreEqual(MapCityMarks.Preview.g, dot.color.g, 0.001f);
                    Assert.IsTrue(layer.HaloOf(index).enabled, "a soft halo");
                    Assert.AreEqual(MapHudPalette.Cyan.b, layer.HaloOf(index).color.b, 0.001f);
                    Assert.Less(layer.HaloOf(index).color.a, 0.5f, "soft");
                }

                // The warehouse city stays amber under the preview.
                Fb12OfferFixture.ShowAnkaraWarehouse();
                layer.ApplyViewport(844, 390, true);
                if (layer.DotOf(ankara).enabled)
                    Assert.AreEqual(MapCityMarks.Warehouse.r, layer.DotOf(ankara).color.r, 0.001f, "the warehouse keeps its colour");

                layer.ClearPreview();
                layer.ApplyViewport(844, 390, false);
                Assert.IsFalse(layer.Previewed(ankara));
                Assert.IsFalse(layer.Previewed(izmir));
                if (layer.DotOf(izmir).enabled)
                    Assert.AreEqual(before.r, layer.DotOf(izmir).color.r, 0.001f, "back as before");
                Assert.IsFalse(layer.HaloOf(izmir).enabled);
                MapWarehouseStore.ClearOverride();
            });
        }

        [Test]
        public void Dots_LockedCitiesAreFaint_OnlyWhenTheCityStateSaysSo()
        {
            WithMapScene((shell, bar, layer, camera, canvas) =>
            {
                Pose(shell, bar, layer, camera, canvas, 0);
                try
                {
                    var izmir = layer.IndexOfCity("izmir");
                    Assert.AreEqual(MapCityMark.Quiet, layer.MarkOf("izmir"), "no city read: as before");
                    var cities = new[]
                    {
                        new ClientCityTerms("tr-06-ankara", true, 0, "", 0, false, "", false),
                        new ClientCityTerms("tr-35-izmir", false, 2, "1240000", 4, false, "310000", false)
                    };
                    MapCityStore.Override(MapCitySnapshot.Fixture(new ClientCityState("tr-06-ankara", "city_unlock_v1", "LGC", 2, cities)));
                    layer.ApplyViewport(844, 390, true);
                    Assert.AreEqual(MapCityMark.Locked, layer.MarkOf("izmir"));
                    Assert.AreEqual(MapCityMark.Quiet, layer.MarkOf("ankara"), "an open city stays quiet");
                    AssertDot(layer, camera, izmir, MapCityMark.Locked, 390f);
                    Assert.Less(layer.DotOf(izmir).color.a, MapCityMarks.Quiet.a, "fainter than an open city");

                    MapCityStore.ClearOverride();
                    layer.ApplyViewport(844, 390, true);
                    Assert.AreEqual(MapCityMark.Quiet, layer.MarkOf("izmir"));
                }
                finally
                {
                    MapCityStore.ClearOverride();
                }
            });
        }

        /// <summary>
        /// Owner decision (akış 8): a locked city carries a small Material Symbols lock over its faint dot; an open city
        /// never does, and without a city read no city does.
        /// </summary>
        [Test]
        public void Dots_LockedCitiesCarryALock_OpenCitiesNever()
        {
            WithMapScene((shell, bar, layer, camera, canvas) =>
            {
                Pose(shell, bar, layer, camera, canvas, 0);
                try
                {
                    var izmir = layer.IndexOfCity("izmir");
                    var ankara = layer.IndexOfCity("ankara");
                    AssertNoLock(layer, -1, "no city read");

                    var cities = new[]
                    {
                        new ClientCityTerms("tr-06-ankara", true, 0, "", 0, false, "", false),
                        new ClientCityTerms("tr-35-izmir", false, 2, "1240000", 4, false, "310000", false)
                    };
                    MapCityStore.Override(MapCitySnapshot.Fixture(new ClientCityState("tr-06-ankara", "city_unlock_v1", "LGC", 2, cities)));
                    layer.ApplyViewport(844, 390, true);
                    Assert.AreEqual(MapCityMark.Locked, layer.MarkOf("izmir"));
                    var mark = layer.LockOf(izmir);
                    Assert.IsNotNull(mark);
                    Assert.IsTrue(mark.enabled, "the locked city shows its lock");
                    Assert.IsNotNull(mark.sprite);
                    Assert.AreSame(UiIcons.Get(UiIcons.Lock), mark.sprite, "Material Symbols 'lock'");
                    Assert.Greater(mark.sortingOrder, layer.DotOf(izmir).sortingOrder, "over its dot");
                    Assert.AreEqual(HideFlags.DontSave, mark.gameObject.hideFlags & HideFlags.DontSave, "never saved with the scene");
                    var lockPixels = mark.bounds.size.x / (2f * camera.orthographicSize) * 390f;
                    Assert.AreEqual(MapCityMarks.LockPoints * UiScale.Screen(390f), lockPixels, 1.5f, "LockPoints across");
                    AssertNoLock(layer, izmir, "only the locked city");
                    Assert.IsFalse(layer.LockOf(ankara) != null && layer.LockOf(ankara).enabled, "an open city never");

                    MapCityStore.ClearOverride();
                    layer.ApplyViewport(844, 390, true);
                    AssertNoLock(layer, -1, "the read goes, the lock goes");
                }
                finally
                {
                    MapCityStore.ClearOverride();
                }
            });
        }

        static void AssertNoLock(MapMarkerLayer layer, int except, string what)
        {
            for (var i = 0; i < layer.MarkerCount; i++)
            {
                if (i == except)
                    continue;
                var mark = layer.LockOf(i);
                Assert.IsFalse(mark != null && mark.enabled, what + ": marker " + i);
            }
        }

        [Test]
        public void SelectedCity_WearsTwoRings_TheOuterSpreadsOnce_WithoutAllocating()
        {
            WithMapScene((shell, bar, layer, camera, canvas) =>
            {
                Pose(shell, bar, layer, camera, canvas, 0);
                var ankara = layer.IndexOfCity("ankara");
                Assert.IsTrue(layer.InnerRing == null || !layer.InnerRing.enabled, "no rings without a selection");

                var preferences = new MemoryPreferences();
                preferences.Write((int)FacilityEffectsQuality.High);
                layer.EffectsSettings = new FacilityEffectsSettings(preferences, new FacilityDeviceCapability(4096, 4, 45));
                Assert.IsTrue(layer.TrySelect(ScreenOf(layer, camera, ankara, 844, 390), out var city));
                Assert.AreEqual("ankara", city);
                layer.ApplyViewport(844, 390, true);

                var inner = layer.InnerRing;
                var outer = layer.OuterRing;
                Assert.IsNotNull(inner);
                Assert.IsNotNull(outer);
                Assert.IsTrue(inner.enabled);
                Assert.IsTrue(outer.enabled);
                var dot = layer.DotOf(ankara).transform.position;
                Assert.AreEqual(dot.x, inner.transform.position.x, 0.0001f);
                Assert.AreEqual(dot.y, outer.transform.position.y, 0.0001f);
                var units = MapMarkerLod.UnitsPerPixel(camera.orthographicSize, 390f);
                Assert.AreEqual(MapCityMarks.InnerRingPoints, inner.transform.localScale.x / units, 0.05f, "the inner ring, in points");
                Assert.AreEqual(MapCityMarks.OuterRingPoints, outer.transform.localScale.x / units, 0.05f, "the outer ring at rest outside Play mode");
                Assert.IsFalse(layer.Spreading);
                Assert.AreEqual(MapHudPalette.Cyan.g, outer.color.g, 0.001f, "cyan, never amber");

                // A tap starts the spread: the outer ring leaves the inner one and grows to its place in 0.4 s.
                layer.BeginSpread();
                Assert.IsTrue(layer.Spreading);
                layer.StepSpread(0f);
                Assert.AreEqual(MapCityMarks.InnerRingPoints, outer.transform.localScale.x / units, 0.05f);
                Assert.AreEqual(1f, outer.color.a, 0.001f);
                var last = outer.transform.localScale.x;
                Assert.That(() => layer.StepSpread(0.016f), Is.Not.AllocatingGCMemory());
                for (var i = 0; i < 10 && layer.Spreading; i++)
                {
                    layer.StepSpread(0.05f);
                    Assert.GreaterOrEqual(outer.transform.localScale.x, last);
                    last = outer.transform.localScale.x;
                }

                Assert.IsFalse(layer.Spreading, "over after " + MapCityMarks.SpreadSeconds + " s");
                Assert.AreEqual(MapCityMarks.OuterRingPoints, outer.transform.localScale.x / units, 0.05f);
                Assert.AreEqual(MapCityMarks.OuterRingAlpha, outer.color.a, 0.001f);
                var rest = outer.transform.localScale.x;
                layer.StepSpread(1f);
                Assert.AreEqual(rest, outer.transform.localScale.x, 0.00001f, "then it stays");

                // Effects Low: no motion, the ring is in place at once.
                preferences.Write((int)FacilityEffectsQuality.Low);
                layer.EffectsSettings = new FacilityEffectsSettings(preferences, new FacilityDeviceCapability(4096, 4, 45));
                layer.BeginSpread();
                Assert.IsFalse(layer.Spreading);
                layer.ApplyViewport(844, 390, true);
                Assert.AreEqual(MapCityMarks.OuterRingPoints, outer.transform.localScale.x / units, 0.05f);

                // The rings go when the selection goes.
                Assert.IsTrue(layer.TryLabelRect("ankara", out _));
                layer.ClearSelection();
                layer.ApplyViewport(844, 390, true);
                Assert.IsFalse(inner.enabled);
                Assert.IsFalse(outer.enabled);
            });
        }

        [Test]
        public void Tap_TwentyTwoPointsFromADot_SelectsItsCity_OnADenseScreen()
        {
            WithMapScene((shell, bar, layer, camera, canvas) =>
            {
                // 2532x1170 is 3 px per point: 22 pt is 66 px, beyond the old fixed 48 px radius.
                Pose(shell, bar, layer, camera, canvas, 2);
                var index = layer.IndexOfCity("trabzon");
                var at = ScreenOf(layer, camera, index, 2532, 1170);
                Assert.IsTrue(layer.TrySelect(at + new Vector2(0f, 66f), out var city));
                Assert.AreEqual("trabzon", city);
                layer.ClearSelection();
                var beyond = at + new Vector2(0f, MapCityMarks.HitRadiusPixels(1170f) + 6f);
                Assert.IsFalse(layer.TrySelect(beyond, out city) && city == "trabzon", "outside the target it is not this city");
            });
        }

        [Test]
        public void Names_HaveNoPlate_AndNeverSitUnderTheTabBarOrTheStatusChip_ThreeSizes()
        {
            WithMapScene((shell, bar, layer, camera, canvas) =>
            {
                // A read that failed: the status chip is on the map (the only time it speaks without a delivery).
                MapOperationStrip.Override(MapOperationSnapshot.Error());
                var root = canvas.transform.Find("CityLabels");
                for (var s = 0; s < Screens.Length; s++)
                {
                    var width = (int)Screens[s].x;
                    var height = (int)Screens[s].y;
                    for (var pan = 0; pan < 3; pan++)
                    {
                        Pose(shell, bar, layer, camera, canvas, s);
                        // Slide the map down so the southern cities come to the bar's height.
                        camera.transform.position += new Vector3(0f, camera.orthographicSize * 0.35f * pan, 0f);
                        layer.ApplyViewport(width, height, true);
                        var label = width + "x" + height + " pan " + pan;
                        Assert.IsTrue(shell.TryTabBarScreenRect(width, height, out var tabs), label + " the tab bar is laid out");
                        Assert.IsTrue(shell.TryStatusScreenRect(width, height, out var chip), label + " the status chip shows");
                        var plates = root.GetComponentsInChildren<Image>(true);
                        for (var i = 0; i < plates.Length; i++)
                        {
                            if (plates[i].name.StartsWith("Plate_", StringComparison.Ordinal))
                                Assert.IsFalse(plates[i].enabled, label + " " + plates[i].name + " draws no plate");
                        }

                        var shown = 0;
                        for (var i = 0; i < layer.MarkerCount; i++)
                        {
                            if (!layer.TryLabelCenter(i, out _))
                                continue;
                            var id = IdAt(layer, i);
                            Assert.IsTrue(layer.TryLabelRect(id, out var name), label + " " + id);
                            shown++;
                            Assert.IsFalse(name.Overlaps(tabs), label + ": " + id + " sits under the tab bar " + name + " " + tabs);
                            Assert.IsFalse(name.Overlaps(chip), label + ": " + id + " sits under the status chip " + name + " " + chip);
                        }

                        if (pan == 0)
                            Assert.GreaterOrEqual(shown, 4, label + " names show");
                    }
                }
            });
        }

        /// <summary>
        /// Owner, 21 Dec: at 844×390 with the map moved as far north as it goes, Mersin, Adana, Gaziantep, Şanlıurfa
        /// and Antalya were drawn under the tab bar. With all 81 cities (as in play mode), on 844×390 and 1920×1080:
        /// moved north, no name overlaps the tab bar or the top chips' band and every dot still shows; back at the
        /// opening, every name that showed before shows again. Engine-free twin: <see cref="MapCityNameChromeTests"/>.
        /// </summary>
        [Test]
        public void Names_HideUnderTheTabBarAndTheTopChips_WhenTheMapIsMovedNorth_AndComeBack()
        {
            WithMapScene((shell, bar, layer, camera, canvas) =>
            {
                layer.CompleteCities();
                Assert.AreEqual(MapCities.All.Length, layer.MarkerCount, "every city, as in play mode");
                for (var i = 0; i < layer.MarkerCount; i++)
                    layer.ReceiveCityName(i, MapCities.All[i].NameTr);

                for (var s = 0; s < 2; s++)
                {
                    var width = (int)Screens[s].x;
                    var height = (int)Screens[s].y;
                    var label = width + "x" + height;
                    Pose(shell, bar, layer, camera, canvas, s);
                    var aspect = width / (float)height;
                    MapCameraRig.TurkeyOpening(aspect, width, height, Safes[s], UiScale.Screen(height), out var opening, out var size);
                    camera.orthographicSize = size;
                    camera.transform.position = new Vector3(opening.x, opening.y, MapCameraRig.CameraZ);
                    layer.ApplyViewport(width, height, true);
                    var before = new bool[layer.MarkerCount];
                    var shown = 0;
                    for (var i = 0; i < layer.MarkerCount; i++)
                    {
                        before[i] = layer.TryLabelCenter(i, out _);
                        if (before[i])
                            shown++;
                    }

                    Assert.GreaterOrEqual(shown, 4, label + " names show at the opening");

                    MapPlayArea.Bounds(out _, out var max);
                    var north = MapPlayArea.Clamp(new Vector2(opening.x, max.y), size, aspect);
                    camera.transform.position = new Vector3(north.x, north.y, MapCameraRig.CameraZ);
                    layer.ApplyViewport(width, height, true);
                    Assert.IsTrue(shell.TryTabBarScreenRect(width, height, out var tabs), label + " the tab bar is laid out");
                    var chips = MapCommandLayout.Evaluate(width, height, Safes[s], false).Header;
                    var underBar = 0;
                    for (var i = 0; i < layer.MarkerCount; i++)
                    {
                        var id = IdAt(layer, i);
                        Assert.IsTrue(layer.DotOf(i).enabled, label + " north: " + id + " keeps its dot");
                        Assert.IsTrue(layer.TryMarkerScreen(i, out var dot), id);
                        if (tabs.Contains(dot))
                            underBar++;
                        if (!layer.TryLabelRect(id, out var name))
                            continue;
                        Assert.IsFalse(name.Overlaps(tabs), label + " north: " + id + " sits under the tab bar " + name + " " + tabs);
                        Assert.IsFalse(name.Overlaps(chips), label + " north: " + id + " sits under the top chips " + name + " " + chips);
                    }

                    Assert.Greater(underBar, 0, label + " north: some dots are at the tab bar");

                    camera.transform.position = new Vector3(opening.x, opening.y, MapCameraRig.CameraZ);
                    layer.ApplyViewport(width, height, true);
                    for (var i = 0; i < layer.MarkerCount; i++)
                        Assert.AreEqual(before[i], layer.TryLabelCenter(i, out _), label + " back at the opening: " + IdAt(layer, i) + " shown");
                }
            });
        }

        [Test]
        public void SeaNames_NeverSitUnderTheTabBar_ThreeSizes()
        {
            WithMapScene((shell, bar, layer, camera, canvas) =>
            {
                // The owner's frame: at 1920x1080 "Akdeniz" showed through the floating tab bar.
                var water = MapWaterLabelLayer.Attach(shell.gameObject.scene);
                var placed = new MapWaterLabelLayer.Placed[16];
                for (var s = 0; s < Screens.Length; s++)
                {
                    var width = (int)Screens[s].x;
                    var height = (int)Screens[s].y;
                    Pose(shell, bar, layer, camera, canvas, s);
                    water.Refresh(width, height, Safes[s], LocaleCodes.Turkish, false);
                    Assert.IsTrue(shell.TryTabBarScreenRect(width, height, out var tabs));
                    var copied = water.CopyPlaced(placed);
                    for (var i = 0; i < copied; i++)
                        Assert.IsFalse(placed[i].Bounds.Overlaps(tabs), width + "x" + height + ": " + placed[i].Text + " sits under the tab bar " + placed[i].Bounds + " " + tabs);
                }
            });
        }

        [Test]
        public void Transport_IsOffTheMapWhileRoadIsTheOnlyMode_AndReturnsInGlassWithASecond()
        {
            WithMapScene((shell, bar, layer, camera, canvas) =>
            {
                Assert.IsTrue(MapTransportMenu.IsLive(MapTransportMenu.Road));
                Assert.AreEqual(1, MapTransportMenu.LiveModes, "v2.0: road only");
                Assert.IsFalse(MapTransportMenu.HasChoice);
                for (var s = 0; s < Screens.Length; s++)
                {
                    Pose(shell, bar, layer, camera, canvas, s);
                    var label = Screens[s].x + "x" + Screens[s].y;
                    Assert.IsNotNull(shell.Transport, label + " the control is kept for rail");
                    Assert.IsFalse(shell.Transport.Root.gameObject.activeSelf, label + " not on the map");
                    Assert.IsFalse(shell.TryTransportScreenRects((int)Screens[s].x, (int)Screens[s].y, out _, out _), label + " nothing for names to avoid");
                }

                // A second live mode (rail, later): the control is back, in glass, a full touch target.
                MapTransportMenu.LiveModesForTests = 2;
                Assert.IsTrue(MapTransportMenu.HasChoice);
                for (var s = 0; s < Screens.Length; s++)
                {
                    Pose(shell, bar, layer, camera, canvas, s);
                    var width = (int)Screens[s].x;
                    var height = (int)Screens[s].y;
                    var label = width + "x" + height;
                    Assert.IsTrue(shell.Transport.Root.gameObject.activeSelf, label);
                    Assert.IsTrue(shell.TryTransportScreenRects(width, height, out var button, out _), label);
                    var point = UiScale.Screen(height);
                    Assert.GreaterOrEqual(button.width, UiMetrics.MinTouch * point - 0.5f, label + " touch width");
                    Assert.GreaterOrEqual(button.height, UiMetrics.MinTouch * point - 0.5f, label + " touch height");
                    Assert.GreaterOrEqual(button.xMin, Safes[s].xMin - 0.5f, label + " inside the safe area");
                    Assert.GreaterOrEqual(button.yMin, Safes[s].yMin - 0.5f, label + " inside the safe area");
                    var fill = shell.Transport.Button.transform.Find("Fill");
                    Assert.IsNotNull(fill, label + " glass fill");
                    Assert.IsNotNull(shell.Transport.Button.transform.Find("Line"), label + " glass line");
                    Assert.AreEqual(MapHudPalette.Glass, fill.GetComponent<Image>().color, label);
                    // It hides behind an open management panel as before.
                    shell.OpenManagement(MapModule.Jobs);
                    shell.SetManagementExpanded(true);
                    Assert.IsFalse(shell.Transport.Root.gameObject.activeSelf, label + " hidden behind a panel");
                    shell.CloseContext();
                    Assert.IsTrue(shell.Transport.Root.gameObject.activeSelf, label);
                }
            });
        }

        [Test]
        public void StatusLine_IsSilentWhileUnconfigured_InEveryBuild_AndSpeaksWhenTheReadFails()
        {
            WithMapScene((shell, bar, layer, camera, canvas) =>
            {
                Pose(shell, bar, layer, camera, canvas, 0);
                var builds = new bool?[] { true, false, null };
                foreach (var locale in new[] { LocaleCodes.English, LocaleCodes.Turkish, LocaleCodes.German })
                {
                    LocaleService.TrySelect(locale);
                    for (var b = 0; b < builds.Length; b++)
                    {
                        DevBuild.OverrideForTests = builds[b];
                        var label = locale + " dev=" + builds[b];
                        shell.PresentStripForTests(MapOperationSnapshot.Unconfigured());
                        Assert.IsFalse(shell.SummaryVisible, label + ": no status line while operations are unconfigured");
                        Assert.AreEqual(string.Empty, shell.SummaryText, label);
                        Assert.IsFalse(shell.TryStatusScreenRect(844, 390, out _), label + ": nothing for names to avoid");

                        shell.PresentStripForTests(MapOperationSnapshot.Error());
                        Assert.IsTrue(shell.SummaryVisible, label + ": the read failed, the plain warning shows");
                        Assert.IsFalse(string.IsNullOrWhiteSpace(shell.SummaryText), label);
                        Assert.AreEqual(MapCommandShell.LoadedLine(OpsContent.Table, OpsContent.StripError), shell.SummaryText, label);
                    }
                }
            });
        }

        // --- helpers ------------------------------------------------------------------------------------------------

        delegate void SceneBody(MapCommandShell shell, AppTabBar bar, MapMarkerLayer layer, Camera camera, Canvas canvas);

        static void WithMapScene(SceneBody body)
        {
            MapSceneSetup.EnsureLocalization();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            MapDispatchDemo.End();
            MapJobsStore.ClearOverride();
            MapWarehouseStore.ClearOverride();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                var shellCanvas = shell.GetComponentInParent<Canvas>();
                var bar = shell.AttachTabBar(shellCanvas.transform as RectTransform);
                AppNavigation.BlockSceneLoad = true;
                AppNavigation.SceneAvailableOverride = _ => false;
                body(shell, bar, FindInScene<MapMarkerLayer>(scene), FindInScene<MapCameraRig>(scene).GetComponent<Camera>(), LabelCanvas(scene));
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        static void Pose(MapCommandShell shell, AppTabBar bar, MapMarkerLayer layer, Camera camera, Canvas canvas, int s)
        {
            var width = (int)Screens[s].x;
            var height = (int)Screens[s].y;
            var scale = MapHudLayout.CanvasScale(width, height);
            var shellCanvas = shell.GetComponentInParent<Canvas>();
            if (shellCanvas != null)
                shellCanvas.scaleFactor = scale;
            canvas.scaleFactor = scale;
            shell.Apply(width, height, Safes[s]);
            bar.Apply(width, height, Safes[s]);

            var aspect = width / (float)height;
            MapFrames.WorldPresentation(out var worldMin, out var worldMax);
            MapFrames.Turkey(out var turkeyMin, out var turkeyMax);
            MapViewMath.Fit(turkeyMin, turkeyMax, aspect, MapFrames.TurkeyFocusPadding, out var center, out var size);
            size = MapViewMath.ClampSize(size, MapFrames.MinimumOrthographicSize(aspect), MapFrames.MaximumOrthographicSize(aspect));
            MapCameraRig.PresentationTravel(MapScope.Turkey, size, width, height, Safes[s], worldMin, worldMax, out var travelMin, out var travelMax);
            center = MapViewMath.ClampCenter(center, size, aspect, travelMin, travelMax);
            camera.orthographic = true;
            camera.aspect = aspect;
            camera.orthographicSize = size;
            camera.transform.position = new Vector3(center.x, center.y, MapCameraRig.CameraZ);
            layer.PosedSafeArea = Safes[s];
            layer.ApplyViewport(width, height, true);
        }

        static void AssertDot(MapMarkerLayer layer, Camera camera, int index, MapCityMark mark, float height)
        {
            var dot = layer.DotOf(index);
            Assert.IsTrue(dot.enabled);
            var units = MapMarkerLod.UnitsPerPixel(camera.orthographicSize, height);
            var pixels = dot.transform.lossyScale.x / units;
            Assert.AreEqual(MapCityMarks.Points(mark) * UiScale.Screen(height), pixels, 0.05f, mark + " dot size in points");
            var expected = MapCityMarks.ColorOf(mark);
            Assert.AreEqual(expected.r, dot.color.r, 0.001f, mark + " colour");
            Assert.AreEqual(expected.g, dot.color.g, 0.001f, mark + " colour");
            Assert.AreEqual(expected.b, dot.color.b, 0.001f, mark + " colour");
        }

        static Vector2 ScreenOf(MapMarkerLayer layer, Camera camera, int index, int width, int height)
        {
            var world = layer.DotOf(index).transform.position;
            var units = MapMarkerLod.UnitsPerPixel(camera.orthographicSize, height);
            var center = new Vector2(camera.transform.position.x, camera.transform.position.y);
            return MapMarkerLod.ToScreen(new Vector2(world.x, world.y), center, units, width, height);
        }

        static string IdAt(MapMarkerLayer layer, int index)
        {
            return layer.DotOf(index).transform.parent.GetComponent<MapCityMarker>().CityId;
        }

        static bool Hits(Rect rect, Vector2 center, float radius)
        {
            var x = center.x < rect.xMin ? rect.xMin : (center.x > rect.xMax ? rect.xMax : center.x);
            var y = center.y < rect.yMin ? rect.yMin : (center.y > rect.yMax ? rect.yMax : center.y);
            var dx = center.x - x;
            var dy = center.y - y;
            return dx * dx + dy * dy < radius * radius;
        }

        static Canvas LabelCanvas(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.transform.Find("CityLabels") != null && root.TryGetComponent<Canvas>(out var canvas))
                    return canvas;
            }

            Assert.Fail("no canvas with CityLabels");
            return null;
        }

        static T FindInScene<T>(Scene scene) where T : Component
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var found = root.GetComponentInChildren<T>(true);
                if (found != null)
                    return found;
            }

            Assert.Fail("no " + typeof(T).Name + " in the scene");
            return null;
        }
    }
}
