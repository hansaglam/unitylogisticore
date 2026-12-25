using System;
using System.Text;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Sea names around Türkiye (owner decision, 13 Dec): every sea is named; Karadeniz and Akdeniz sit in the
    /// middle of the sea, wide and letter-spaced; Ege is medium, between the islands; Marmara is small and shows
    /// only zoomed in; big seas show from further out; no name covers a city marker or plate, a route line or a
    /// road-event icon, and a blocked name moves or hides. These checks are engine-free: the screens are posed with
    /// the same static maths the layer uses (camera fit, HUD viewport, canvas scale, city obstacles, plate
    /// placement), so they hold at 844×390, 932×430, 1920×1080 and 2868×1320 whatever the Game view is.
    /// </summary>
    public sealed class MapSeaNameTests
    {
        static readonly Rect Phone844 = new Rect(47f, 21f, 750f, 369f);
        static readonly Rect Compact932 = new Rect(32f, 16f, 868f, 398f);
        static readonly Rect Phone2868 = new Rect(186f, 60f, 2496f, 1200f);

        /// <summary>The grey road network, as the layer builds it.</summary>
        static readonly MapWaterRoadLines Roads = new MapWaterRoadLines();

        [Test]
        public void Catalog_EverySeaHasANameSizeAndOpenWaterPlaces()
        {
            var black = Water("black_sea");
            var med = Water("mediterranean_sea");
            var aegean = Water("aegean_sea");
            var marmara = Water("marmara_sea");
            Assert.AreEqual(MapContent.WaterBlackSea, black.Key);
            Assert.AreEqual(MapContent.WaterMediterranean, med.Key);
            Assert.AreEqual(MapContent.WaterAegean, aegean.Key);
            Assert.AreEqual(MapContent.WaterMarmara, marmara.Key);
            Assert.AreEqual(MapWaterCatalog.WaterSize.Big, black.Size);
            Assert.AreEqual(MapWaterCatalog.WaterSize.Big, med.Size);
            Assert.AreEqual(MapWaterCatalog.WaterSize.Medium, aegean.Size);
            Assert.AreEqual(MapWaterCatalog.WaterSize.Small, marmara.Size);
            Assert.IsTrue(black.HasLanes);
            Assert.IsTrue(med.HasLanes);
            Assert.IsFalse(aegean.HasLanes);
            Assert.IsFalse(marmara.HasLanes);

            // The Black Sea's first lane runs through the middle of the basin: north of Sinop (42.03N), south of
            // Crimea (44.39N), coast to coast. It replaces the 39.5E coastal anchor (owner decision 13 Dec).
            var middle = black.Places[0];
            Assert.Greater(middle.FromLatitude, 42.6f);
            Assert.Less(middle.FromLatitude, 44.0f);
            Assert.Less(middle.FromLongitude, 29.0f);
            Assert.Greater(middle.ToLongitude, 39.5f);
            Assert.AreEqual(middle.MidLongitude, black.Longitude, 0.001f);
            Assert.AreEqual(middle.MidLatitude, black.Latitude, 0.001f);
            Assert.Greater(black.Longitude, 33f);
            Assert.Less(black.Longitude, 36f);

            // The Mediterranean's first lane runs south of Crete (34.8N at Gavdos) and Cyprus (34.56N).
            var sea = med.Places[0];
            Assert.Less(sea.FromLatitude, 34.5f);
            Assert.Less(sea.FromLongitude, 15f);
            Assert.Greater(sea.ToLongitude, 34f);
            Assert.AreEqual(sea.MidLongitude, med.Longitude, 0.001f);

            // The Aegean in the Icarian Sea first (between Ikaria, Patmos and Naxos); Marmara inside its basin.
            Assert.AreEqual(26.2f, aegean.Places[0].FromLongitude, 0.05f);
            Assert.AreEqual(37.15f, aegean.Places[0].FromLatitude, 0.05f);
            for (var k = 0; k < marmara.Places.Length; k++)
            {
                Assert.Greater(marmara.Places[k].FromLongitude, 27.1f);
                Assert.Less(marmara.Places[k].FromLongitude, 29.0f);
                Assert.Greater(marmara.Places[k].FromLatitude, 40.4f);
                Assert.Less(marmara.Places[k].FromLatitude, 41.0f);
            }

            for (var i = 0; i < MapWaterCatalog.All.Length; i++)
            {
                var entry = MapWaterCatalog.All[i];
                Assert.Greater(entry.Places.Length, 0, entry.Id);
                Assert.LessOrEqual(entry.Places.Length, MapWaterCatalog.MaxPlaces, entry.Id);
            }
        }

        [Test]
        public void Zoom_BigSeasShowFirstThenTheAegeanThenMarmara()
        {
            var black = Water("black_sea");
            var med = Water("mediterranean_sea");
            var aegean = Water("aegean_sea");
            var marmara = Water("marmara_sea");
            Assert.LessOrEqual(med.MinZoom, black.MinZoom);
            Assert.Less(black.MinZoom, aegean.MinZoom);
            Assert.Less(aegean.MinZoom, marmara.MinZoom);

            var between = (black.MinZoom + aegean.MinZoom) * 0.5f;
            Assert.IsTrue(MapWaterLabels.Shows(black, between, MapScope.Turkey));
            Assert.IsTrue(MapWaterLabels.Shows(med, between, MapScope.Turkey));
            Assert.IsFalse(MapWaterLabels.Shows(aegean, between, MapScope.Turkey));

            Pose(1920, 1080, Full(1920, 1080), 1f, out var frame);
            Assert.IsTrue(MapWaterLabels.Shows(aegean, frame.Zoom, MapScope.Turkey));
            Assert.IsFalse(MapWaterLabels.Shows(marmara, frame.Zoom, MapScope.Turkey));
            foreach (var size in new[] { new Vector2(844f, 390f), new Vector2(1920f, 1080f), new Vector2(2868f, 1320f) })
            {
                var aspect = size.x / size.y;
                MapFrames.Turkey(out var min, out var max);
                MapViewMath.Fit(min, max, aspect, MapFrames.TurkeyFocusPadding, out _, out var turkey);
                var world = MapFrames.MaximumOrthographicSize(aspect);
                var fit = MapWaterLabels.Zoom(turkey, world);
                var closest = MapWaterLabels.Zoom(MapFrames.MinimumOrthographicSize(aspect), world);
                Assert.IsFalse(MapWaterLabels.Shows(marmara, fit, MapScope.Turkey), size + " fit " + fit);
                Assert.IsTrue(MapWaterLabels.Shows(marmara, closest, MapScope.Turkey), size + " closest " + closest);
                Assert.IsTrue(MapWaterLabels.Shows(black, fit, MapScope.Turkey), size.ToString());
            }
        }

        [Test]
        public void Lane_CentresAWideTrackedNameInTheVisibleSea()
        {
            var inputs = Empty();
            var black = MapWaterCatalog.IndexOf("black_sea");
            SetLane(inputs, black, 0, new Vector2(300f, 600f), new Vector2(1500f, 600f));
            inputs.Names[black] = "Karadeniz";
            var count = inputs.Choose(5.5f, MapScope.Turkey);
            Assert.AreEqual(1, count);
            Assert.AreEqual(black, inputs.Chosen[0]);
            Assert.AreEqual(0, MapWaterLabels.PlaceOf(black));
            Assert.AreEqual(0, MapWaterLabels.PositionOf(black));
            var bounds = inputs.Occupied[0];
            Assert.AreEqual(900f, bounds.center.x, 0.5f, "centred on the lane");
            Assert.AreEqual(600f, bounds.center.y, 0.5f);
            var label = bounds.width - MapCountryLabels.CollisionGapX * 2f;
            var natural = MapWaterLabels.Width("Karadeniz", inputs.Glyph * MapWaterLabels.BigFont);
            var em = inputs.Glyph / MapWaterLabels.GlyphFactor * MapWaterLabels.BigFont;
            Assert.AreEqual(natural + MapWaterLabels.TrackMax * em * 8f, label, 1f, "a long lane gets the widest spacing");
            SetLane(inputs, black, 0, new Vector2(700f, 600f), new Vector2(1100f, 600f));
            inputs.Choose(5.5f, MapScope.Turkey);
            label = inputs.Occupied[0].width - MapCountryLabels.CollisionGapX * 2f;
            Assert.AreEqual(400f * MapWaterLabels.LaneShare, label, 1f, "a shorter lane: the name spans its share");
            Assert.AreEqual(900f, inputs.Occupied[0].center.x, 0.5f);
            SetLane(inputs, black, 0, new Vector2(300f, 600f), new Vector2(1500f, 600f));
            Assert.Greater(MapWaterLabels.TrackingOf(black), 0f);

            // Only part of the lane on screen: the name sits in the middle of the visible part.
            SetLane(inputs, black, 0, new Vector2(-900f, 600f), new Vector2(1500f, 600f));
            inputs.Choose(5.5f, MapScope.Turkey);
            var hole = new Rect(inputs.Viewport.xMin + MapWaterLabels.ViewportInset + MapCountryLabels.CollisionGapX, 0f, 0f, 0f);
            Assert.AreEqual((hole.xMin + 1500f) * 0.5f, inputs.Occupied[0].center.x, 0.5f);

            // Off the top of the viewport (under the bar): hidden, not pulled to the coast.
            SetLane(inputs, black, 0, new Vector2(300f, 1050f), new Vector2(1500f, 1050f));
            Assert.AreEqual(0, inputs.Choose(5.5f, MapScope.Turkey));
            Assert.AreEqual(MapWaterLabels.Reject.Offscreen, MapWaterLabels.ReasonOf(black));
        }

        [Test]
        public void Lane_MovesAlongThenToTheNextLaneThenHides_OnCitiesRoutesAndEvents()
        {
            var inputs = Empty();
            var black = MapWaterCatalog.IndexOf("black_sea");
            inputs.Names[black] = "Karadeniz";
            SetLane(inputs, black, 0, new Vector2(300f, 600f), new Vector2(1500f, 600f));
            SetLane(inputs, black, 1, new Vector2(300f, 400f), new Vector2(1500f, 400f));
            SetLane(inputs, black, 2, new Vector2(300f, 800f), new Vector2(1500f, 800f));

            // A plate in the middle: the name steps along its lane, clear of it.
            var plate = new Rect(880f, 590f, 60f, 24f);
            inputs.Blockers[0] = plate;
            inputs.BlockerCount = 1;
            Assert.AreEqual(1, inputs.Choose(5.5f, MapScope.Turkey));
            Assert.AreEqual(0, MapWaterLabels.PlaceOf(black));
            Assert.AreNotEqual(0, MapWaterLabels.PositionOf(black));
            Assert.IsFalse(MapCountryLabels.Overlaps(inputs.Occupied[0], plate));

            // The whole middle lane covered: the next lane.
            inputs.Blockers[0] = new Rect(250f, 560f, 1300f, 80f);
            Assert.AreEqual(1, inputs.Choose(5.5f, MapScope.Turkey));
            Assert.AreEqual(1, MapWaterLabels.PlaceOf(black));
            Assert.AreEqual(400f, inputs.Occupied[0].center.y, 0.5f);

            // A route line across lanes 1 and 2 and an event icon on lane 2: the name keeps the route's pad.
            inputs.SetRoute(new Vector2(900f, 300f), new Vector2(900f, 900f));
            var count = inputs.Choose(5.5f, MapScope.Turkey);
            Assert.AreEqual(1, count);
            Assert.IsFalse(MapWaterLabels.HitsLines(inputs.Occupied[0], inputs.Lines));

            inputs.Blockers[1] = new Rect(250f, 360f, 1300f, 80f);
            inputs.Blockers[2] = new Rect(250f, 760f, 1300f, 80f);
            inputs.BlockerCount = 3;
            Assert.AreEqual(0, inputs.Choose(5.5f, MapScope.Turkey));
            Assert.AreEqual(MapWaterLabels.Reject.Blocker, MapWaterLabels.ReasonOf(black));

            inputs.BlockerCount = 0;
            inputs.SetRoutes(
                new[] { new Vector2(250f, 600f), new Vector2(1550f, 600f) },
                new[] { new Vector2(250f, 400f), new Vector2(1550f, 400f) },
                new[] { new Vector2(250f, 800f), new Vector2(1550f, 800f) });
            Assert.AreEqual(0, inputs.Choose(5.5f, MapScope.Turkey));
            Assert.AreEqual(MapWaterLabels.Reject.Route, MapWaterLabels.ReasonOf(black));
        }

        [Test]
        public void Spot_TakesTheNextIslandGapWhenTheFirstIsBlocked()
        {
            var inputs = Empty();
            var aegean = MapWaterCatalog.IndexOf("aegean_sea");
            inputs.Names[aegean] = "Ege Denizi";
            SetSpot(inputs, aegean, 0, new Vector2(500f, 500f));
            SetSpot(inputs, aegean, 1, new Vector2(500f, 300f));
            SetSpot(inputs, aegean, 2, new Vector2(700f, 300f));
            Assert.AreEqual(1, inputs.Choose(6f, MapScope.Turkey));
            Assert.AreEqual(0, MapWaterLabels.PlaceOf(aegean));
            var icon = MapWaterLabelLayer.EventRect(new Vector2(500f, 500f), MapRoadEventLayer.IconPoints);
            inputs.Blockers[0] = icon;
            inputs.BlockerCount = 1;
            Assert.AreEqual(1, inputs.Choose(6f, MapScope.Turkey));
            Assert.AreEqual(1, MapWaterLabels.PlaceOf(aegean));
            Assert.IsFalse(MapCountryLabels.Overlaps(inputs.Occupied[0], icon));
            Assert.AreEqual(500f, inputs.Occupied[0].center.x, 0.5f);
            Assert.AreEqual(300f, inputs.Occupied[0].center.y, 0.5f);
        }

        [Test]
        public void Choose_IsDeterministicAndAllocatesNothing()
        {
            Pose(1920, 1080, Full(1920, 1080), 1f, out var frame);
            var inputs = frame.Inputs;
            var first = inputs.Choose(frame.Zoom, MapScope.Turkey);
            var ids = new int[first];
            Array.Copy(inputs.Chosen, ids, first);
            var rects = new Rect[first];
            Array.Copy(inputs.Occupied, rects, first);
            for (var i = 0; i < 3; i++)
                inputs.Choose(frame.Zoom, MapScope.Turkey);

            var before = GC.GetAllocatedBytesForCurrentThread();
            var last = 0;
            for (var i = 0; i < 200; i++)
                last = inputs.Choose(frame.Zoom, MapScope.Turkey);
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(first, last);
            for (var i = 0; i < first; i++)
            {
                Assert.AreEqual(ids[i], inputs.Chosen[i]);
                Assert.AreEqual(rects[i], inputs.Occupied[i]);
            }

            Assert.AreEqual(0L, allocated, "Choose allocated");
        }

        [TestCase(844, 390)]
        [TestCase(932, 430)]
        [TestCase(1920, 1080)]
        [TestCase(2868, 1320)]
        public void TurkeyFrame_ShowsTheSeasClearOfEverything(int width, int height)
        {
            var safe = SafeFor(width, height);
            Pose(width, height, safe, 1f, out var frame);
            var count = frame.Inputs.Choose(frame.Zoom, MapScope.Turkey);
            Log(width + "x" + height + " turkey zoom=" + frame.Zoom.ToString("0.00") + " " + Describe(frame.Inputs, count));

            AssertShown(frame.Inputs, count, "mediterranean_sea");
            AssertShown(frame.Inputs, count, "aegean_sea");
            AssertHidden(frame.Inputs, count, "marmara_sea");
            if (width == 1920)
            {
                // 16:9 shows the middle of the Black Sea below the top bar.
                AssertShown(frame.Inputs, count, "black_sea");
            }
            else
            {
                // On a wide phone the Türkiye frame cuts the Black Sea just north of the coast, under the top bar:
                // the middle of the sea is not on screen, so the name waits for a step out instead of sitting on the
                // coast (owner decision 13 Dec replaced the 39.5E coastal anchor).
                AssertHidden(frame.Inputs, count, "black_sea");
                Assert.AreNotEqual(MapWaterLabels.Reject.Zoom, MapWaterLabels.ReasonOf(MapWaterCatalog.IndexOf("black_sea")));
            }

            AssertClear(frame, count);
            AssertBigSeasCentredAndWide(frame, count);
            AssertSizes(frame, count);

            // English and German names are longer. On 1920 and 2868 the same seas show; on the small phones a long
            // name ("Mediterranean Sea", "Ägäisches Meer") may not fit its strip with this test's generous width
            // estimate (0.7 em a glyph; the layer measures the real text) and then hides, never overlapping.
            foreach (var locale in new[] { "en", "de" })
            {
                var waters = MapWaterCatalog.All;
                for (var i = 0; i < waters.Length; i++)
                    frame.Inputs.Names[i] = NameIn(locale, waters[i].Id);
                count = frame.Inputs.Choose(frame.Zoom, MapScope.Turkey);
                Log(width + "x" + height + " turkey " + locale + " " + Describe(frame.Inputs, count));
                if (width >= 1920)
                {
                    AssertShown(frame.Inputs, count, "mediterranean_sea");
                    AssertShown(frame.Inputs, count, "aegean_sea");
                }
                else
                {
                    AssertShownOrRoomless(frame.Inputs, count, "mediterranean_sea");
                    AssertShownOrRoomless(frame.Inputs, count, "aegean_sea");
                }

                AssertHidden(frame.Inputs, count, "marmara_sea");
                AssertClear(frame, count);
                AssertBigSeasCentredAndWide(frame, count);
            }
        }

        /// <summary>
        /// Owner, 21 Dec: the map opens on all of Türkiye inside the play area, which stops at 44N, so the three
        /// middle lanes lie under the top chips. On 16:9 the name takes the last lane (42.1N, the open water of the
        /// eastern basin), in every language, clear of every marker, plate, route and button. On the wide phones the
        /// strip of sea left there is the coastal plates' (owner decision 13 Dec: hidden rather than on the coast).
        /// </summary>
        [TestCase(844, 390)]
        [TestCase(932, 430)]
        [TestCase(1920, 1080)]
        [TestCase(2868, 1320)]
        public void OpeningView_ShowsKaradenizOn16By9(int width, int height)
        {
            var safe = SafeFor(width, height);
            var aspect = width / (float)height;
            MapCameraRig.TurkeyOpening(aspect, width, height, safe, UiScale.Factor(height), out var center, out var size);
            PoseAt(width, height, safe, center, size, out var frame);
            var black = MapWaterCatalog.IndexOf("black_sea");
            foreach (var locale in new[] { "tr", "en", "de" })
            {
                var waters = MapWaterCatalog.All;
                for (var i = 0; i < waters.Length; i++)
                    frame.Inputs.Names[i] = NameIn(locale, waters[i].Id);
                var count = frame.Inputs.Choose(frame.Zoom, MapScope.Turkey);
                Log(width + "x" + height + " opening " + locale + " zoom=" + frame.Zoom.ToString("0.00") + " " + Describe(frame.Inputs, count));
                if (width == 1920)
                {
                    AssertShown(frame.Inputs, count, "black_sea");
                    Assert.AreEqual(3, MapWaterLabels.PlaceOf(black), "the opening view's lane");
                }
                else
                {
                    AssertHidden(frame.Inputs, count, "black_sea");
                    Assert.AreNotEqual(MapWaterLabels.Reject.Zoom, MapWaterLabels.ReasonOf(black));
                }

                AssertHidden(frame.Inputs, count, "marmara_sea");
                AssertClear(frame, count);
                AssertBigSeasCentredAndWide(frame, count);
            }

            // The Editor's Game view (MapWaterLabelTests opens the scene there): Türkiye × OpeningMargin over the
            // whole screen. The name shows too.
            if (width == 1920)
            {
                MapFrames.Turkey(out var min, out var max);
                MapViewMath.Fit(min, max, aspect, MapPlayArea.OpeningMargin, out var whole, out var wholeSize);
                PoseAt(width, height, safe, MapPlayArea.Clamp(whole, wholeSize, aspect), wholeSize, out frame);
                var count = frame.Inputs.Choose(frame.Zoom, MapScope.Turkey);
                AssertShown(frame.Inputs, count, "black_sea");
                AssertClear(frame, count);
            }
        }

        /// <summary>
        /// Owner, 21 Dec (second request): the play area reaches 51°E. At the farthest view moved all the way east
        /// the Caspian is on screen: on 16:9 its name shows, in every language; on the wide phones the name is
        /// wider than the strip of Caspian inside the safe area, so it waits (off screen, never on the edge).
        /// Moved all the way north, Karadeniz shows in the middle of the sea on every screen. Nothing overlaps.
        /// (Third request: the area is also taller, 32.6-45°N; this view is the farthest zoom.)
        /// </summary>
        [TestCase(844, 390)]
        [TestCase(932, 430)]
        [TestCase(1920, 1080)]
        [TestCase(2868, 1320)]
        public void WiderPlayArea_EastShowsTheCaspian_NorthShowsKaradeniz(int width, int height)
        {
            var safe = SafeFor(width, height);
            var aspect = width / (float)height;
            var farthest = MapPlayArea.MaximumOrthographicSize(aspect);
            MapCameraRig.TurkeyOpening(aspect, width, height, safe, UiScale.Factor(height), out var opening, out _);
            var caspian = MapWaterCatalog.IndexOf("caspian_sea");

            var east = MapPlayArea.Clamp(opening + new Vector2(1000f, 0f), farthest, aspect);
            Assert.IsTrue(MapProjection.TryUnproject(new Vector2(east.x + farthest * aspect, east.y), out _, out var eastEdge));
            Assert.AreEqual(MapPlayArea.MaxLongitude, eastEdge, 0.01d, "the view reaches the area's east edge");
            Assert.Greater(eastEdge, 49.87d, "past Baku, on the Caspian's west shore");
            PoseAt(width, height, safe, east, farthest, out var frame);
            foreach (var locale in new[] { "tr", "en", "de" })
            {
                var waters = MapWaterCatalog.All;
                for (var i = 0; i < waters.Length; i++)
                    frame.Inputs.Names[i] = NameIn(locale, waters[i].Id);
                frame.Inputs.Names[caspian] = locale == "tr" ? "Hazar Denizi" : locale == "en" ? "Caspian Sea" : "Kaspisches Meer";
                var count = frame.Inputs.Choose(frame.Zoom, MapScope.Turkey);
                Log(width + "x" + height + " east " + locale + " caspian=" + MapWaterLabels.ReasonOf(caspian) + " " + Describe(frame.Inputs, count));
                if (width == 1920)
                    AssertShown(frame.Inputs, count, "caspian_sea");
                else
                    Assert.AreEqual(MapWaterLabels.Reject.Offscreen, MapWaterLabels.ReasonOf(caspian), locale);
                AssertClear(frame, count);
            }

            var north = MapPlayArea.Clamp(opening + new Vector2(0f, 1000f), farthest, aspect);
            PoseAt(width, height, safe, north, farthest, out frame);
            var shown = frame.Inputs.Choose(frame.Zoom, MapScope.Turkey);
            Log(width + "x" + height + " north " + Describe(frame.Inputs, shown));
            AssertShown(frame.Inputs, shown, "black_sea");
            Assert.Less(MapWaterLabels.PlaceOf(MapWaterCatalog.IndexOf("black_sea")), 3, "a middle-of-the-sea lane");
            AssertClear(frame, shown);
        }

        /// <summary>
        /// Owner, 21 Dec (third request): "the area grows a little north-south (north ~45°N, south ~33°N). The opening
        /// does not change, Türkiye fills the screen; scrolled up the Black Sea shows, scrolled down Cyprus shows.
        /// Karadeniz may stay hidden at the opening on the phone; it shows when scrolled up or zoomed in." From the
        /// opening view, at the opening's zoom: moved all the way north, Karadeniz shows in the middle of the sea in
        /// every language, clear of everything; moved all the way south, all of Cyprus is on the map the HUD leaves
        /// free, above the floating tab bar, on every screen (the south edge is 32.6°N for that). Zoomed in
        /// one step (the + button, × 1.25 about the screen's centre) the sea moves further under the top chips, so
        /// on the phones Karadeniz shows once the zoomed-in map is moved north (no single zoom-in step about any
        /// point of the free map shows it on its own; measured, see the 21 Dec report).
        /// </summary>
        [TestCase(844, 390)]
        [TestCase(932, 430)]
        [TestCase(1920, 1080)]
        [TestCase(2868, 1320)]
        public void TallerPlayArea_NorthShowsKaradeniz_SouthShowsCyprus_ZoomedInNorthShowsKaradeniz(int width, int height)
        {
            var safe = SafeFor(width, height);
            var aspect = width / (float)height;
            MapCameraRig.TurkeyOpening(aspect, width, height, safe, UiScale.Factor(height), out var opening, out var size);
            var black = MapWaterCatalog.IndexOf("black_sea");

            var north = MapPlayArea.Clamp(opening + new Vector2(0f, 1000f), size, aspect);
            Assert.IsTrue(MapProjection.TryUnproject(new Vector2(north.x, north.y + size), out var top, out _));
            Assert.AreEqual(MapPlayArea.MaxLatitude, top, 0.01d, "the view reaches the area's north edge");
            PoseAt(width, height, safe, north, size, out var frame);
            foreach (var locale in new[] { "tr", "en", "de" })
            {
                var waters = MapWaterCatalog.All;
                for (var i = 0; i < waters.Length; i++)
                    frame.Inputs.Names[i] = NameIn(locale, waters[i].Id);
                var count = frame.Inputs.Choose(frame.Zoom, MapScope.Turkey);
                Log(width + "x" + height + " north " + locale + " zoom=" + frame.Zoom.ToString("0.00") + " " + Describe(frame.Inputs, count));
                AssertShown(frame.Inputs, count, "black_sea");
                Assert.Less(MapWaterLabels.PlaceOf(black), 3, locale + " a middle-of-the-sea lane");
                AssertClear(frame, count);
                AssertBigSeasCentredAndWide(frame, count);
            }

            // Moved all the way south: all of Cyprus (34.56-35.70N, 32.27-34.60E) is on the free map, above the
            // floating tab bar and under the top chips, on every screen (manager decision, 21 Dec: ~33°N, 32.7°N; it is
            // 32.6°N because at 32.7°N the south tip at 844×390 missed the tab bar by half a pixel).
            var south = MapPlayArea.Clamp(opening - new Vector2(0f, 1000f), size, aspect);
            Assert.IsTrue(MapProjection.TryUnproject(new Vector2(south.x, south.y - size), out var bottom, out _));
            Assert.AreEqual(MapPlayArea.MinLatitude, bottom, 0.01d, "the view reaches the area's south edge");
            var free = MapPlayArea.FreeMap(width, height, safe, UiScale.Factor(height));
            var units = MapMarkerLod.UnitsPerPixel(size, height);
            var cyprusLow = MapMarkerLod.ToScreen(MapProjection.Project(34.56d, 32.27d), south, units, width, height);
            var cyprusHigh = MapMarkerLod.ToScreen(MapProjection.Project(35.70d, 34.60d), south, units, width, height);
            var nicosia = MapMarkerLod.ToScreen(MapProjection.Project(35.17d, 33.36d), south, units, width, height);
            Log(width + "x" + height + " south cyprus " + cyprusLow + "-" + cyprusHigh + " nicosia " + nicosia + " free " + free);
            Assert.GreaterOrEqual(cyprusLow.y, safe.yMin, "all of Cyprus is on screen");
            Assert.GreaterOrEqual(nicosia.y, free.yMin, "Nicosia is above the tab bar");
            Assert.LessOrEqual(cyprusHigh.y, free.yMax, "under the top chips");
            Assert.GreaterOrEqual(cyprusLow.x, free.xMin);
            Assert.LessOrEqual(cyprusHigh.x, free.xMax);
            Assert.GreaterOrEqual(cyprusLow.y, free.yMin, "all of Cyprus is above the tab bar");

            // One zoom-in step (MapCameraRig.ZoomIn: × 1.25 about the screen's centre) from the opening, then moved
            // all the way north at that zoom.
            MapCameraRig.ZoomStep(MapScope.Turkey, opening, size, new Vector2(width * 0.5f, height * 0.5f), 1.25f, aspect, width, height, safe, Vector2.zero, Vector2.zero, out var closer, out var closerSize);
            Assert.AreEqual(size / 1.25f, closerSize, 0.001f);
            var closerNorth = MapPlayArea.Clamp(closer + new Vector2(0f, 1000f), closerSize, aspect);
            PoseAt(width, height, safe, closerNorth, closerSize, out frame);
            foreach (var locale in new[] { "tr", "en", "de" })
            {
                var waters = MapWaterCatalog.All;
                for (var i = 0; i < waters.Length; i++)
                    frame.Inputs.Names[i] = NameIn(locale, waters[i].Id);
                var count = frame.Inputs.Choose(frame.Zoom, MapScope.Turkey);
                Log(width + "x" + height + " zoomed-in north " + locale + " zoom=" + frame.Zoom.ToString("0.00") + " " + Describe(frame.Inputs, count));
                AssertShown(frame.Inputs, count, "black_sea");
                Assert.Less(MapWaterLabels.PlaceOf(black), 3, locale + " a middle-of-the-sea lane");
                AssertClear(frame, count);
            }
        }

        [TestCase(844, 390)]
        [TestCase(932, 430)]
        [TestCase(1920, 1080)]
        [TestCase(2868, 1320)]
        public void OneStepOut_ShowsKaradenizInTheMiddleOfTheSea(int width, int height)
        {
            var safe = SafeFor(width, height);
            Pose(width, height, safe, 1.6f, out var frame);
            var count = frame.Inputs.Choose(frame.Zoom, MapScope.Turkey);
            Log(width + "x" + height + " out zoom=" + frame.Zoom.ToString("0.00") + " " + Describe(frame.Inputs, count));
            AssertShown(frame.Inputs, count, "black_sea");
            AssertShown(frame.Inputs, count, "mediterranean_sea");
            AssertHidden(frame.Inputs, count, "marmara_sea");
            Assert.AreEqual(0, MapWaterLabels.PlaceOf(MapWaterCatalog.IndexOf("black_sea")), "the middle lane");
            AssertClear(frame, count);
            AssertBigSeasCentredAndWide(frame, count);
        }

        [TestCase(844, 390)]
        [TestCase(932, 430)]
        [TestCase(1920, 1080)]
        [TestCase(2868, 1320)]
        public void ZoomedOnIstanbul_ShowsASmallMarmara(int width, int height)
        {
            var safe = SafeFor(width, height);
            Pose(width, height, safe, 0f, out var frame, MapProjection.Project(40.75, 28.6));
            var count = frame.Inputs.Choose(frame.Zoom, MapScope.Turkey);
            Log(width + "x" + height + " marmara zoom=" + frame.Zoom.ToString("0.00") + " roads=" + frame.RoadPieces + " " + Describe(frame.Inputs, count));
            Assert.Greater(frame.RoadPieces, 0, "the grey roads show this close");
            Assert.Less(frame.RoadPieces, Roads.PieceCount, "only the road pieces in view are collected");
            // Owner decision, 13 Dec: grey state roads do not block the Marmara name (motorways, plates, markers,
            // city names, routes, event icons and the transport button still do; the font is unchanged). With that,
            // the name shows at every screen, phones included: on 844x390 and 932x430 the basin is ~180 px wide and
            // only the last spot (west of Marmara Island) is clear of the plates and the motorways.
            AssertShown(frame.Inputs, count, "marmara_sea");
            var marmara = MapWaterCatalog.IndexOf("marmara_sea");
            var bounds = Bounds(frame.Inputs, count, "marmara_sea");
            Log(width + "x" + height + " marmara place=" + MapWaterLabels.PlaceOf(marmara) + " shift=" + MapWaterLabels.PositionOf(marmara)
                + " rect=" + bounds + " roads under it=" + RoadsUnder(frame, bounds));
            if (width < 1920)
                Assert.AreEqual(MapWaterCatalog.All[marmara].Places.Length - 1, MapWaterLabels.PlaceOf(marmara), "the spot west of Marmara Island");

            AssertClear(frame, count);
            AssertSizes(frame, count);
        }

        [TestCase(844, 390)]
        [TestCase(932, 430)]
        [TestCase(1920, 1080)]
        [TestCase(2868, 1320)]
        public void Roads_BlockOnlyWhileTheyShow_AndOnlyThePiecesInView(int width, int height)
        {
            var safe = SafeFor(width, height);
            var aspect = width / (float)height;

            // The Türkiye frame: the grey network shows and every sea name keeps clear of it (AssertClear checks
            // every corridor of the network, not only the collected pieces).
            Pose(width, height, safe, 1f, out var turkey);
            Assert.IsTrue(MapWaterRoadLines.Shows(turkey.Size, aspect));
            Assert.Greater(turkey.RoadPieces, 0);
            var count = turkey.Inputs.Choose(turkey.Zoom, MapScope.Turkey);
            AssertClear(turkey, count);

            // Every collected piece reaches into the screen grown by the pad.
            var pad = turkey.Inputs.Lines.Pad;
            var screen = new Rect(-pad, -pad, width + pad * 2f, height + pad * 2f);
            for (var j = turkey.Inputs.RouteLines; j < turkey.Inputs.Lines.Count; j++)
                Assert.IsTrue(MapCountryLabels.Overlaps(screen, turkey.Inputs.Lines.Bounds[j]) || turkey.Inputs.Lines.Bounds[j].width < 0.01f || turkey.Inputs.Lines.Bounds[j].height < 0.01f, "piece " + j + " is off screen");

            // The world framing: the grey lines are hidden there (MapRoadNetworkLayer), so they block nothing.
            var world = MapFrames.MaximumOrthographicSize(aspect);
            PoseAt(width, height, safe, turkey.Center, world, out var far);
            Assert.IsFalse(MapWaterRoadLines.Shows(world, aspect));
            Assert.AreEqual(0, far.RoadPieces);
            Assert.AreEqual(far.Inputs.RouteLines, far.Inputs.Lines.Count);
        }

        [Test]
        public void Road_MovesTheNameAlongThenOffTheLaneThenHidesIt()
        {
            // World = screen − (960, 540) for a camera at the origin, one unit a pixel, on 1920x1080.
            var center = Vector2.zero;
            var inputs = Empty();
            var black = MapWaterCatalog.IndexOf("black_sea");
            inputs.Names[black] = "Karadeniz";
            SetLane(inputs, black, 0, new Vector2(300f, 600f), new Vector2(1500f, 600f));
            inputs.SetRoutes(new[] { new Vector2(-9000f, -9000f), new Vector2(-9001f, -9000f) });
            Assert.AreEqual(1, inputs.Choose(5.5f, MapScope.Turkey));
            var free = inputs.Occupied[0];

            // A road crossing the middle of the lane: the name steps along the lane, clear of it.
            AddWorldRoads(inputs, center, new[] { new Vector2(900f, 300f), new Vector2(900f, 900f) });
            Assert.AreEqual(1, inputs.Choose(5.5f, MapScope.Turkey));
            Assert.AreEqual(0, MapWaterLabels.PlaceOf(black));
            var along = MapWaterLabels.PositionOf(black);
            Assert.Greater(along, 0);
            Assert.Less(along, MapWaterLabels.LanePositions, "still on the lane");
            Assert.IsFalse(MapWaterLabels.HitsLines(inputs.Occupied[0], inputs.Lines));

            // A coast road running just under the lane, inside the pad along its whole length: the name steps off
            // the lane, to the side away from the road.
            var grazing = free.yMin - inputs.Lines.Pad + 2f;
            AddWorldRoads(inputs, center, new[] { new Vector2(200f, grazing), new Vector2(1600f, grazing) });
            Assert.AreEqual(1, inputs.Choose(5.5f, MapScope.Turkey));
            Assert.GreaterOrEqual(MapWaterLabels.PositionOf(black), MapWaterLabels.LanePositions, "off the lane");
            Assert.Greater(inputs.Occupied[0].center.y, 600f, "away from the road");
            Assert.IsFalse(MapWaterLabels.HitsLines(inputs.Occupied[0], inputs.Lines));

            // A road along the lane itself: no position keeps the pad, the name hides.
            AddWorldRoads(inputs, center, new[] { new Vector2(200f, 600f), new Vector2(1600f, 600f) });
            Assert.AreEqual(0, inputs.Choose(5.5f, MapScope.Turkey));
            Assert.AreEqual(MapWaterLabels.Reject.Route, MapWaterLabels.ReasonOf(black));
        }

        [Test]
        public void Road_ShiftsASpotNameWestThenHidesIt()
        {
            var center = Vector2.zero;
            var inputs = Empty();
            var aegean = MapWaterCatalog.IndexOf("aegean_sea");
            inputs.Names[aegean] = "Ege Denizi";
            SetSpot(inputs, aegean, 0, new Vector2(800f, 500f));
            inputs.SetRoutes(new[] { new Vector2(-9000f, -9000f), new Vector2(-9001f, -9000f) });
            Assert.AreEqual(1, inputs.Choose(5.5f, MapScope.Turkey));
            var free = inputs.Occupied[0];
            Assert.AreEqual(0, MapWaterLabels.PositionOf(aegean));

            // A coast road just east of the label: it shifts west and still covers its spot.
            var east = free.xMax + inputs.Lines.Pad - 2f;
            AddWorldRoads(inputs, center, new[] { new Vector2(east, 300f), new Vector2(east, 700f) });
            Assert.AreEqual(1, inputs.Choose(5.5f, MapScope.Turkey));
            Assert.AreEqual(1, MapWaterLabels.PositionOf(aegean), "shifted west");
            Assert.IsTrue(inputs.Occupied[0].Contains(new Vector2(800f, 500f)), "the spot stays inside the name");
            Assert.IsFalse(MapWaterLabels.HitsLines(inputs.Occupied[0], inputs.Lines));

            // A road through the spot: hidden.
            AddWorldRoads(inputs, center, new[] { new Vector2(800f, 300f), new Vector2(800f, 700f) });
            Assert.AreEqual(0, inputs.Choose(5.5f, MapScope.Turkey));
            Assert.AreEqual(MapWaterLabels.Reject.Route, MapWaterLabels.ReasonOf(aegean));
        }

        [Test]
        public void StateRoads_DoNotBlockMarmara_MotorwaysDo_OtherSeasKeepClearOfBoth()
        {
            // Only Marmara passes state roads (owner decision, 13 Dec).
            for (var i = 0; i < MapWaterCatalog.All.Length; i++)
                Assert.AreEqual(MapWaterCatalog.All[i].Id == "marmara_sea", MapWaterLabels.PassesStateRoads(i), MapWaterCatalog.All[i].Id);
            Assert.IsFalse(MapWaterLabels.PassesStateRoads(-1));

            // The network keeps its road classes: both appear, and each piece is marked like its corridor.
            Assert.Greater(Roads.StateRoadPieceCount, 0);
            Assert.Less(Roads.StateRoadPieceCount, Roads.PieceCount);

            var center = Vector2.zero;
            var inputs = Empty();
            var marmara = MapWaterCatalog.IndexOf("marmara_sea");
            var aegean = MapWaterCatalog.IndexOf("aegean_sea");
            inputs.Names[marmara] = "Marmara Denizi";
            inputs.Names[aegean] = "Ege Denizi";
            SetSpot(inputs, marmara, 0, new Vector2(500f, 500f));
            SetSpot(inputs, aegean, 0, new Vector2(1300f, 500f));
            inputs.SetRoutes(new[] { new Vector2(-9000f, -9000f), new Vector2(-9001f, -9000f) });
            var close = MapWaterCatalog.All[marmara].MinZoom + 0.1f;
            Assert.AreEqual(2, inputs.Choose(close, MapScope.Turkey));

            // A state road through both spots: Marmara stays on its spot, the Aegean hides.
            var through = new[] { new Vector2(500f, 300f), new Vector2(500f, 700f) };
            var throughAegean = new[] { new Vector2(1300f, 300f), new Vector2(1300f, 700f) };
            AddWorldRoads(inputs, center, new[] { true, true }, through, throughAegean);
            Assert.AreEqual(1, inputs.Choose(close, MapScope.Turkey));
            Assert.AreEqual(marmara, inputs.Chosen[0]);
            Assert.AreEqual(0, MapWaterLabels.PositionOf(marmara), "on its spot");
            Assert.IsTrue(MapWaterLabels.HitsLines(inputs.Occupied[0], inputs.Lines), "it does sit on the state road");
            Assert.IsFalse(MapWaterLabels.HitsLines(inputs.Occupied[0], inputs.Lines, true));
            Assert.AreEqual(MapWaterLabels.Reject.Route, MapWaterLabels.ReasonOf(aegean));

            // The same lines as motorways: Marmara hides too.
            AddWorldRoads(inputs, center, new[] { false, false }, through, throughAegean);
            Assert.AreEqual(0, inputs.Choose(close, MapScope.Turkey));
            Assert.AreEqual(MapWaterLabels.Reject.Route, MapWaterLabels.ReasonOf(marmara));
            Assert.AreEqual(MapWaterLabels.Reject.Route, MapWaterLabels.ReasonOf(aegean));

            // A delivery route through the Marmara spot still blocks it, state road or not.
            inputs.SetRoutes(through);
            AddWorldRoads(inputs, center, new[] { true }, throughAegean);
            Assert.AreEqual(0, inputs.Choose(close, MapScope.Turkey));
            Assert.AreEqual(MapWaterLabels.Reject.Route, MapWaterLabels.ReasonOf(marmara));
        }

        [TestCase(844, 390)]
        [TestCase(932, 430)]
        [TestCase(1920, 1080)]
        [TestCase(2868, 1320)]
        public void Roads_CollectAndChoose_AreDeterministicAndAllocateNothing(int width, int height)
        {
            var safe = SafeFor(width, height);
            Pose(width, height, safe, 1f, out var frame);
            var inputs = frame.Inputs;
            var near = frame.Center + new Vector2(0.4f, -0.2f);
            var first = inputs.AddRoads(Roads, frame.Center, frame.Size, width, height);
            var points = new Vector2[inputs.Lines.Points.Length];
            Array.Copy(inputs.Lines.Points, points, points.Length);
            var bounds = new Rect[inputs.Lines.Bounds.Length];
            Array.Copy(inputs.Lines.Bounds, bounds, bounds.Length);
            var chosen = inputs.Choose(frame.Zoom, MapScope.Turkey);
            for (var i = 0; i < 3; i++)
            {
                inputs.AddRoads(Roads, near, frame.Size, width, height);
                inputs.AddRoads(Roads, frame.Center, frame.Size, width, height);
                inputs.Choose(frame.Zoom, MapScope.Turkey);
            }

            var before = GC.GetAllocatedBytesForCurrentThread();
            var last = 0;
            var lastChosen = 0;
            for (var i = 0; i < 100; i++)
            {
                inputs.AddRoads(Roads, near, frame.Size, width, height);
                inputs.Choose(frame.Zoom, MapScope.Turkey);
                last = inputs.AddRoads(Roads, frame.Center, frame.Size, width, height);
                lastChosen = inputs.Choose(frame.Zoom, MapScope.Turkey);
            }

            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(0L, allocated, "collecting road pieces and choosing allocated");
            Assert.AreEqual(first, last);
            Assert.AreEqual(chosen, lastChosen);
            for (var j = 0; j < inputs.Lines.Count; j++)
                Assert.AreEqual(bounds[j], inputs.Lines.Bounds[j]);
            for (var p = 0; p < points.Length; p++)
                Assert.AreEqual(points[p], inputs.Lines.Points[p]);
        }


        // ---- engine-free frame -------------------------------------------------------------------------------

        sealed class Inputs
        {
            public Vector2[] From;
            public Vector2[] To;
            public string[] Names;
            public float Glyph = 10f;
            public float Line = 18f;
            public Rect Viewport = new Rect(100f, 80f, 1600f, 900f);
            public Rect[] Blockers = new Rect[512];
            public int BlockerCount;
            public MapWaterLabels.Lines Lines;
            public int RouteLines;
            public int RoutePoints;
            public readonly int[] Chosen = new int[MapWaterLabels.Capacity];
            public readonly Rect[] Occupied = new Rect[MapWaterLabels.Capacity];

            public int Choose(float zoom, MapScope scope)
            {
                return MapWaterLabels.Choose(
                    zoom,
                    scope,
                    From,
                    To,
                    Names,
                    Glyph,
                    null,
                    Line,
                    Viewport,
                    Blockers,
                    BlockerCount,
                    Lines,
                    Chosen,
                    Occupied);
            }

            public void SetRoute(Vector2 a, Vector2 b)
            {
                SetRoutes(new[] { a, b });
            }

            /// <summary>Route polylines, with room after them for every road piece (<see cref="AddRoads"/>).</summary>
            public void SetRoutes(params Vector2[][] routes)
            {
                var total = 0;
                for (var i = 0; i < routes.Length; i++)
                    total += routes[i].Length;
                RouteLines = routes.Length;
                RoutePoints = total;
                var lines = new MapWaterLabels.Lines
                {
                    Points = new Vector2[total + Roads.PointCount],
                    Start = new int[routes.Length + Roads.PieceCount],
                    Length = new int[routes.Length + Roads.PieceCount],
                    Bounds = new Rect[routes.Length + Roads.PieceCount],
                    StateRoad = new bool[routes.Length + Roads.PieceCount],
                    Count = routes.Length,
                    Pad = MapWaterLabelLayer.RoutePad(1080f)
                };
                var at = 0;
                for (var i = 0; i < routes.Length; i++)
                {
                    lines.Start[i] = at;
                    lines.Length[i] = routes[i].Length;
                    var min = routes[i][0];
                    var max = routes[i][0];
                    for (var p = 0; p < routes[i].Length; p++)
                    {
                        lines.Points[at + p] = routes[i][p];
                        min = Vector2.Min(min, routes[i][p]);
                        max = Vector2.Max(max, routes[i][p]);
                    }

                    lines.Bounds[i] = new Rect(min, max - min);
                    at += routes[i].Length;
                }

                Lines = lines;
            }

            /// <summary>Drops any road pieces, then appends those in view of the pose when the road network shows.</summary>
            public int AddRoads(MapWaterRoadLines roads, Vector2 center, float size, int width, int height)
            {
                Lines.Count = RouteLines;
                if (!MapWaterRoadLines.Shows(size, width / (float)height))
                    return 0;
                return roads.Append(center, MapMarkerLod.UnitsPerPixel(size, height), width, height, ref Lines, RoutePoints);
            }
        }

        struct Frame
        {
            public Inputs Inputs;
            public float Zoom;
            public int Width;
            public int Height;
            public float Scale;
            public int CityObstacles;
            public int EventStart;
            public Vector2 Center;
            public float Size;
            public int RoadPieces;
        }

        static Inputs Empty()
        {
            var waters = MapWaterCatalog.All;
            var inputs = new Inputs
            {
                From = new Vector2[waters.Length * MapWaterLabels.PlaceSlots],
                To = new Vector2[waters.Length * MapWaterLabels.PlaceSlots],
                Names = new string[waters.Length]
            };
            for (var i = 0; i < inputs.From.Length; i++)
            {
                inputs.From[i] = new Vector2(float.NaN, float.NaN);
                inputs.To[i] = inputs.From[i];
            }

            return inputs;
        }

        static void SetLane(Inputs inputs, int water, int place, Vector2 from, Vector2 to)
        {
            inputs.From[water * MapWaterLabels.PlaceSlots + place] = from;
            inputs.To[water * MapWaterLabels.PlaceSlots + place] = to;
        }

        /// <summary>
        /// Replaces the road pieces with custom roads given in screen pixels of a 1920x1080 screen whose camera sits
        /// at <paramref name="center"/> with one world unit a pixel, through the same collector the layer uses.
        /// </summary>
        static void AddWorldRoads(Inputs inputs, Vector2 center, params Vector2[][] screenLines)
        {
            AddWorldRoads(inputs, center, null, screenLines);
        }

        /// <summary>As above; <paramref name="stateRoads"/>[i] marks line i a state road (null: all motorways).</summary>
        static void AddWorldRoads(Inputs inputs, Vector2 center, bool[] stateRoads, params Vector2[][] screenLines)
        {
            var world = new Vector2[screenLines.Length][];
            for (var i = 0; i < screenLines.Length; i++)
            {
                world[i] = new Vector2[screenLines[i].Length];
                for (var p = 0; p < screenLines[i].Length; p++)
                    world[i][p] = screenLines[i][p] - new Vector2(960f, 540f) + center;
            }

            inputs.Lines.Count = inputs.RouteLines;
            inputs.Lines.Pad = MapWaterLabelLayer.RoutePad(1080f);
            new MapWaterRoadLines(world, stateRoads).Append(center, 1f, 1920, 1080, ref inputs.Lines, inputs.RoutePoints);
        }

        static void SetSpot(Inputs inputs, int water, int place, Vector2 at)
        {
            SetLane(inputs, water, place, at, at);
        }

        /// <summary>
        /// Poses the Türkiye frame (as MapWaterLabelTests.PoseCapture does) scaled by <paramref name="sizeFactor"/>
        /// (0 = the closest zoom centred on <paramref name="focus"/>) and fills every input the layer would:
        /// projected places, Turkish names, glyph and line at the screen's canvas scale, city markers and plates
        /// (estimate and the label placement), three road routes and their event icons.
        /// </summary>
        static void PoseAt(int width, int height, Rect safe, Vector2 center, float size, out Frame frame)
        {
            Pose(width, height, safe, -size, out frame, center);
        }

        static void Pose(int width, int height, Rect safe, float sizeFactor, out Frame frame, Vector2? focus = null)
        {
            var aspect = width / (float)height;
            MapFrames.WorldPresentation(out var worldMin, out var worldMax);
            MapFrames.Turkey(out var turkeyMin, out var turkeyMax);
            MapViewMath.Fit(turkeyMin, turkeyMax, aspect, MapFrames.TurkeyFocusPadding, out var center, out var size);
            var turkeyFrame = size;
            size = MapViewMath.ClampSize(size, MapFrames.MinimumOrthographicSize(aspect), MapFrames.MaximumOrthographicSize(aspect));
            MapCameraRig.PresentationTravel(MapScope.Turkey, size, width, height, safe, worldMin, worldMax, out var travelMin, out var travelMax);
            center = MapViewMath.ClampCenter(center, size, aspect, travelMin, travelMax);
            MapCameraRig.FitCitiesInside(center, size, aspect, width, height, safe, worldMin, worldMax, out center, out size);
            if (sizeFactor < 0f)
            {
                size = -sizeFactor;
                center = focus ?? center;
            }
            else if (sizeFactor == 0f)
            {
                size = MapFrames.MinimumOrthographicSize(aspect);
                center = focus ?? center;
            }
            else
            {
                size *= sizeFactor;
            }

            var world = MapFrames.MaximumOrthographicSize(aspect);
            var scale = MapHudLayout.CanvasScale(width, height);
            var fontSize = MapWaterLabelLayer.BaseFontSize(scale);
            var units = MapMarkerLod.UnitsPerPixel(size, height);
            var inputs = Empty();
            MapWaterLabels.ProjectPlaces(center, units, width, height, inputs.From, inputs.To);
            var waters = MapWaterCatalog.All;
            for (var i = 0; i < waters.Length; i++)
                inputs.Names[i] = TurkishName(waters[i].Id);
            inputs.Glyph = fontSize * scale * MapWaterLabels.GlyphFactor;
            inputs.Line = fontSize * scale * MapWaterLabels.LineFactor;
            inputs.Viewport = MapCommandLayout.Evaluate(width, height, safe, false).Viewport;

            var cities = MapCities.All;
            var together = new bool[cities.Length * cities.Length];
            var parent = new int[cities.Length];
            var obstacles = new Rect[cities.Length * 2];
            var count = MapCountryLabels.CityObstacles(center, size, width, height, turkeyFrame, scale, together, parent, obstacles);
            Array.Copy(obstacles, inputs.Blockers, count);
            var plates = Plates(center, size, width, height, safe, turkeyFrame, scale);
            Array.Copy(plates, 0, inputs.Blockers, count, plates.Length);
            count += plates.Length;
            var cityCount = count;

            // Three delivery routes, two of them along the coasts, with an event icon half way along each.
            var routes = new[]
            {
                Route(center, units, width, height, "tr-34-istanbul", "tr-06-ankara"),
                Route(center, units, width, height, "tr-35-izmir", "tr-07-antalya"),
                Route(center, units, width, height, "tr-55-samsun", "tr-61-trabzon")
            };
            inputs.SetRoutes(routes);
            inputs.Lines.Pad = MapWaterLabelLayer.RoutePad(height);
            var roadPieces = inputs.AddRoads(Roads, center, size, width, height);
            for (var i = 0; i < routes.Length; i++)
            {
                var middle = (routes[i][0] + routes[i][routes[i].Length - 1]) * 0.5f;
                inputs.Blockers[count] = MapWaterLabelLayer.EventRect(middle, MapRoadEventLayer.IconPoints * MapRoadEventLayer.OnRouteMultiplier);
                count++;
            }

            inputs.Blockers[count] = TransportButton(width, height, safe);
            count++;

            inputs.BlockerCount = count;
            frame = new Frame
            {
                Inputs = inputs,
                Zoom = MapWaterLabels.Zoom(size, world),
                Width = width,
                Height = height,
                Scale = scale,
                CityObstacles = cityCount,
                EventStart = cityCount,
                Center = center,
                Size = size,
                RoadPieces = roadPieces
            };
        }

        /// <summary>
        /// The transport button inside the map, bottom left, by MapTransportMenu.Layout's own formula; its text is
        /// taken as nine glyphs at 0.6 em ("Transport", "Karayolu") since measuring needs the engine. The scene
        /// tests check the laid-out button.
        /// </summary>
        static Rect TransportButton(int width, int height, Rect safe)
        {
            var metrics = MapCommandLayout.Evaluate(width, height, safe, false);
            var scale = Mathf.Max(0.0001f, MapHudLayout.CanvasScale(width, height));
            var touch = Mathf.Max(MapCommandLayout.TouchPixels(width, height), 1f) / scale;
            var gap = Mathf.Max(4f, metrics.Gap / scale);
            var icon = Mathf.Clamp(touch * 0.52f, 16f, 28f);
            var pad = Mathf.Max(8f, touch * 0.22f);
            var font = metrics.CanvasFont;
            var caption = Mathf.Max(MapTopHud.MinReadableFont, font - 2);
            var text = 9f * font * 0.6f;
            var buttonWidth = pad + icon + pad + text + pad + icon * 0.8f + pad;
            var buttonHeight = Mathf.Max(touch * 1.2f, caption + font + pad * 1.6f);
            return new Rect(
                metrics.Viewport.xMin + gap * scale,
                metrics.Viewport.yMin + gap * scale,
                buttonWidth * scale,
                buttonHeight * scale);
        }

        /// <summary>The city plates as the marker layer places them, with its fallback width estimate.</summary>
        static Rect[] Plates(Vector2 center, float size, int width, int height, Rect safe, float turkeyFrame, float scale)
        {
            var cities = MapCities.All;
            var n = cities.Length;
            var units = MapMarkerLod.UnitsPerPixel(size, height);
            var screen = new Vector2[n];
            for (var i = 0; i < n; i++)
                screen[i] = MapMarkerLod.ToScreen(MapProjection.Project(cities[i].Latitude, cities[i].Longitude), center, units, width, height);
            var together = new bool[n * n];
            var cluster = new int[n];
            MapMarkerLod.Cluster(screen, n, MapMarkerLod.AtCountryScale(size, turkeyFrame), together, cluster);
            var eligible = new bool[n];
            var half = new Vector2[n];
            var order = new int[n];
            var side = new int[n];
            var open = new bool[n];
            var centers = new Vector2[n];
            MapCityLabelLod.PriorityOrder(cities, null, order);
            var maxTier = MapCityLabelLod.MaxTier(size, turkeyFrame, 2);
            var visible = size <= turkeyFrame * 1.35f;
            var font = MapMarkerLayer.LabelFontSize(scale, false);
            for (var i = 0; i < n; i++)
            {
                side[i] = -1;
                eligible[i] = visible
                    && MapMarkerLod.ClusterSize(cluster, n, i) < 2
                    && MapCityLabelLod.TierShows(cities[i].Tier, false, maxTier);
                var plate = Mathf.Clamp(cities[i].NameTr.Length * font * 0.62f + 20f, font * 2.4f, font * 12f);
                half[i] = new Vector2(plate * scale * 0.5f, (font + 10f) * scale * 0.5f);
            }

            var viewport = MapMarkerLayer.LabelViewport(width, height, safe, false);
            MapCityLabelLod.Place(n, screen, eligible, half, -1, order, viewport, side, open, centers);
            var count = 0;
            for (var i = 0; i < n; i++)
            {
                if (open[i])
                    count++;
            }

            var rects = new Rect[count];
            count = 0;
            for (var i = 0; i < n; i++)
            {
                if (!open[i])
                    continue;
                rects[count] = new Rect(centers[i] - half[i], half[i] * 2f);
                count++;
            }

            return rects;
        }

        static Vector2[] Route(Vector2 center, float units, int width, int height, string from, string to)
        {
            Assert.IsTrue(MapCities.TryGet(from, out var a), from);
            Assert.IsTrue(MapCities.TryGet(to, out var b), to);
            var points = new Vector2[9];
            for (var i = 0; i < points.Length; i++)
            {
                var t = i / (float)(points.Length - 1);
                var world = MapProjection.Project(a.Latitude + (b.Latitude - a.Latitude) * t, a.Longitude + (b.Longitude - a.Longitude) * t);
                points[i] = MapMarkerLod.ToScreen(world, center, units, width, height);
            }

            return points;
        }

        static string NameIn(string locale, string id)
        {
            if (locale == "en")
            {
                switch (id)
                {
                    case "black_sea":
                        return "Black Sea";
                    case "mediterranean_sea":
                        return "Mediterranean Sea";
                    case "aegean_sea":
                        return "Aegean Sea";
                    case "marmara_sea":
                        return "Sea of Marmara";
                }
            }
            else if (locale == "de")
            {
                switch (id)
                {
                    case "black_sea":
                        return "Schwarzes Meer";
                    case "mediterranean_sea":
                        return "Mittelmeer";
                    case "aegean_sea":
                        return "Ägäisches Meer";
                    case "marmara_sea":
                        return "Marmarameer";
                }
            }

            return TurkishName(id);
        }

        static string TurkishName(string id)
        {
            switch (id)
            {
                case "black_sea":
                    return "Karadeniz";
                case "mediterranean_sea":
                    return "Akdeniz";
                case "aegean_sea":
                    return "Ege Denizi";
                case "marmara_sea":
                    return "Marmara Denizi";
                default:
                    return id;
            }
        }

        // ---- assertions --------------------------------------------------------------------------------------

        static void AssertClear(Frame frame, int count)
        {
            var inputs = frame.Inputs;
            for (var i = 0; i < count; i++)
            {
                var id = MapWaterCatalog.All[inputs.Chosen[i]].Id;
                var bounds = inputs.Occupied[i];
                Assert.IsTrue(inputs.Viewport.Contains(bounds.min) && inputs.Viewport.Contains(bounds.max), id + " left the viewport " + bounds);
                for (var b = 0; b < inputs.BlockerCount; b++)
                {
                    var what = b < frame.EventStart ? " covered a city marker or plate "
                        : b == inputs.BlockerCount - 1 ? " covered the transport button " : " covered a road-event icon ";
                    Assert.IsFalse(MapCountryLabels.Overlaps(bounds, inputs.Blockers[b]), id + what + inputs.Blockers[b]);
                }

                // Marmara passes grey state roads (owner decision, 13 Dec); every other name keeps clear of both classes.
                var passStateRoads = MapWaterLabels.PassesStateRoads(inputs.Chosen[i]);
                Assert.IsFalse(MapWaterLabels.HitsLines(bounds, inputs.Lines, passStateRoads), id + " covered a route or road line");
                Assert.IsFalse(HitsRoads(frame, bounds, passStateRoads), id + " covered a grey road line");
                for (var j = 0; j < i; j++)
                    Assert.IsFalse(MapCountryLabels.Overlaps(bounds, inputs.Occupied[j]), id + " covered another sea name");
            }
        }

        /// <summary>
        /// True when <paramref name="bounds"/> comes within the route pad of any road segment, checked against every
        /// corridor of the network (not only the pieces the layer appended) while the road network shows. With
        /// <paramref name="motorwaysOnly"/> the state roads are left out (the Marmara name).
        /// </summary>
        static bool HitsRoads(Frame frame, Rect bounds, bool motorwaysOnly = false)
        {
            if (!MapWaterRoadLines.Shows(frame.Size, frame.Width / (float)frame.Height))
                return false;

            var units = MapMarkerLod.UnitsPerPixel(frame.Size, frame.Height);
            var pad = MapWaterLabelLayer.RoutePad(frame.Height);
            var grown = new Rect(bounds.xMin - pad, bounds.yMin - pad, bounds.width + pad * 2f, bounds.height + pad * 2f);
            var edges = MapRoadNetwork.Edges;
            for (var e = 0; e < edges.Length; e++)
            {
                if (motorwaysOnly && !edges[e].Motorway)
                    continue;
                var previous = Vector2.zero;
                for (var p = 0; p < edges[e].Count; p++)
                {
                    var lonLat = MapRoadNetwork.EdgePoint(edges[e], p);
                    var at = MapMarkerLod.ToScreen(MapProjection.Project(lonLat.y, lonLat.x), frame.Center, units, frame.Width, frame.Height);
                    if (p > 0 && MapWaterLabels.Clip(previous, at, grown, out _, out _))
                        return true;
                    previous = at;
                }
            }

            return false;
        }

        /// <summary>The ids (and class) of the network corridors within the route pad of <paramref name="bounds"/>, for the log.</summary>
        static string RoadsUnder(Frame frame, Rect bounds)
        {
            var units = MapMarkerLod.UnitsPerPixel(frame.Size, frame.Height);
            var pad = MapWaterLabelLayer.RoutePad(frame.Height);
            var grown = new Rect(bounds.xMin - pad, bounds.yMin - pad, bounds.width + pad * 2f, bounds.height + pad * 2f);
            var edges = MapRoadNetwork.Edges;
            var text = "";
            for (var e = 0; e < edges.Length; e++)
            {
                var previous = Vector2.zero;
                for (var p = 0; p < edges[e].Count; p++)
                {
                    var lonLat = MapRoadNetwork.EdgePoint(edges[e], p);
                    var at = MapMarkerLod.ToScreen(MapProjection.Project(lonLat.y, lonLat.x), frame.Center, units, frame.Width, frame.Height);
                    if (p > 0 && MapWaterLabels.Clip(previous, at, grown, out _, out _))
                    {
                        text += (text.Length > 0 ? " " : "") + edges[e].Id + (edges[e].Motorway ? "(motorway)" : "(state)");
                        break;
                    }

                    previous = at;
                }
            }

            return text.Length > 0 ? text : "none";
        }

        static void AssertBigSeasCentredAndWide(Frame frame, int count)
        {
            var inputs = frame.Inputs;
            for (var i = 0; i < count; i++)
            {
                var water = inputs.Chosen[i];
                var entry = MapWaterCatalog.All[water];
                if (entry.Size != MapWaterCatalog.WaterSize.Big)
                    continue;

                var place = MapWaterLabels.PlaceOf(water);
                var slot = water * MapWaterLabels.PlaceSlots + place;
                var factor = MapWaterLabels.SizeFactor(entry.Size);
                var line = inputs.Line * factor;
                var halfHeight = line * 0.5f + MapCountryLabels.CollisionGapY;
                var hole = new Rect(
                    inputs.Viewport.xMin + MapWaterLabels.ViewportInset + MapCountryLabels.CollisionGapX,
                    inputs.Viewport.yMin + halfHeight,
                    inputs.Viewport.width - (MapWaterLabels.ViewportInset + MapCountryLabels.CollisionGapX) * 2f,
                    inputs.Viewport.height - halfHeight * 2f);
                Assert.IsTrue(MapWaterLabels.Clip(inputs.From[slot], inputs.To[slot], hole, out var t0, out var t1), entry.Id);
                var a = inputs.From[slot] + (inputs.To[slot] - inputs.From[slot]) * t0;
                var b = inputs.From[slot] + (inputs.To[slot] - inputs.From[slot]) * t1;
                var length = (b - a).magnitude;
                var bounds = inputs.Occupied[i];
                var label = bounds.width - MapCountryLabels.CollisionGapX * 2f;
                var natural = MapWaterLabels.Width(inputs.Names[water], inputs.Glyph * factor);
                var em = inputs.Glyph / MapWaterLabels.GlyphFactor * factor;
                Log(entry.Id + " lane=" + place + " position=" + MapWaterLabels.PositionOf(water)
                    + " width=" + label.ToString("0") + " lane=" + length.ToString("0") + " natural=" + natural.ToString("0")
                    + " tracking=" + MapWaterLabels.TrackingOf(water).ToString("0.0"));
                Assert.GreaterOrEqual(MapWaterLabels.TrackingOf(water), MapWaterLabels.TrackMin * em - 0.01f, entry.Id + " is letter-spaced");
                Assert.Greater(label, natural, entry.Id + " is wider than its plain name");
                Assert.LessOrEqual(label, length * MapWaterLabels.LaneFit + 0.5f, entry.Id + " stays inside its lane");
                if (MapWaterLabels.PositionOf(water) == 0)
                {
                    var middle = (a + b) * 0.5f;
                    Assert.AreEqual(middle.x, bounds.center.x, 0.5f, entry.Id + " is centred in the visible sea");
                    Assert.AreEqual(middle.y, bounds.center.y, 0.5f, entry.Id + " is centred in the visible sea");
                    var wanted = Mathf.Min(length * MapWaterLabels.LaneShare, natural + MapWaterLabels.TrackMax * em * (MapWaterLabels.Glyphs(inputs.Names[water]) - 1));
                    if (MapWaterLabels.TrackingOf(water) > MapWaterLabels.TrackMin * em + 0.01f)
                        Assert.AreEqual(wanted, label, 1f, entry.Id + " spans the sea");
                }
            }
        }

        static void AssertSizes(Frame frame, int count)
        {
            var base14 = MapWaterLabelLayer.BaseFontSize(frame.Scale);
            Assert.Greater(MapWaterLabels.FontSize(base14, MapWaterCatalog.WaterSize.Big), MapWaterLabels.FontSize(base14, MapWaterCatalog.WaterSize.Medium));
            Assert.Greater(MapWaterLabels.FontSize(base14, MapWaterCatalog.WaterSize.Medium), MapWaterLabels.FontSize(base14, MapWaterCatalog.WaterSize.Small));
            var inputs = frame.Inputs;
            for (var i = 0; i < count; i++)
            {
                var entry = MapWaterCatalog.All[inputs.Chosen[i]];
                var height = inputs.Occupied[i].height - MapCountryLabels.CollisionGapY * 2f;
                Assert.AreEqual(inputs.Line * MapWaterLabels.SizeFactor(entry.Size), height, 0.5f, entry.Id + " line height follows its size");
            }
        }

        static void AssertShown(Inputs inputs, int count, string id)
        {
            var index = MapWaterCatalog.IndexOf(id);
            for (var i = 0; i < count; i++)
            {
                if (inputs.Chosen[i] == index)
                    return;
            }

            Assert.Fail(id + " not shown: " + MapWaterLabels.ReasonOf(index));
        }

        static Rect Bounds(Inputs inputs, int count, string id)
        {
            var index = MapWaterCatalog.IndexOf(id);
            for (var i = 0; i < count; i++)
            {
                if (inputs.Chosen[i] == index)
                    return inputs.Occupied[i];
            }

            return default;
        }

        static void AssertShownOrRoomless(Inputs inputs, int count, string id)
        {
            var reason = MapWaterLabels.ReasonOf(MapWaterCatalog.IndexOf(id));
            Assert.IsTrue(
                reason == MapWaterLabels.Reject.Shown || reason == MapWaterLabels.Reject.Viewport || reason == MapWaterLabels.Reject.Blocker
                    || reason == MapWaterLabels.Reject.Route,
                id + " " + reason);
        }

        static void AssertHidden(Inputs inputs, int count, string id)
        {
            var index = MapWaterCatalog.IndexOf(id);
            for (var i = 0; i < count; i++)
                Assert.AreNotEqual(index, inputs.Chosen[i], id + " shown");
        }

        static string Describe(Inputs inputs, int count)
        {
            var text = new StringBuilder();
            foreach (var id in new[] { "black_sea", "mediterranean_sea", "aegean_sea", "marmara_sea" })
            {
                var index = MapWaterCatalog.IndexOf(id);
                text.Append(id).Append('=').Append(MapWaterLabels.ReasonOf(index));
                for (var i = 0; i < count; i++)
                {
                    if (inputs.Chosen[i] == index)
                        text.Append('@').Append(MapWaterLabels.PlaceOf(index)).Append('/').Append(MapWaterLabels.PositionOf(index))
                            .Append(' ').Append(inputs.Occupied[i].center.ToString("0"));
                }

                text.Append(' ');
            }

            return text.ToString();
        }

        /// <summary>Test output; the engine-free reflection runner has no NUnit context, so it falls back to the console.</summary>
        static void Log(string message)
        {
            try
            {
                TestContext.WriteLine(message);
            }
            catch (NullReferenceException)
            {
                Console.WriteLine(message);
            }
        }

        static Rect SafeFor(int width, int height)
        {
            if (width == 844)
                return Phone844;
            if (width == 932)
                return Compact932;
            if (width == 2868)
                return Phone2868;
            return Full(width, height);
        }

        static Rect Full(int width, int height)
        {
            return new Rect(0f, 0f, width, height);
        }

        static MapWaterCatalog.Entry Water(string id)
        {
            var index = MapWaterCatalog.IndexOf(id);
            Assert.GreaterOrEqual(index, 0, id);
            return MapWaterCatalog.All[index];
        }
    }
}
