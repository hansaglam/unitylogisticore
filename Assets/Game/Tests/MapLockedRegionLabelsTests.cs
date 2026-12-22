using System.IO;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner, 21 Dec (item 4): land outside Türkiye is a little darker, and quiet "Avrupa · Yakında" (west) and
    /// "Asya · Yakında" (east and south-east) labels sit on it, in the region menu's words. Engine-free.
    /// </summary>
    public sealed class MapLockedRegionLabelsTests
    {
        [Test]
        public void Anchors_SitBesideTheNeighboursInsideThePlayArea()
        {
            MapPlayArea.Bounds(out var min, out var max);
            var europe = 0;
            var asia = 0;
            for (var i = 0; i < MapLockedRegionLabels.Anchors.Length; i++)
            {
                var anchor = MapLockedRegionLabels.Anchors[i];
                var at = anchor.Region + " " + anchor.Latitude + "," + anchor.Longitude;
                var world = MapProjection.Project(anchor.Latitude, anchor.Longitude);
                Assert.IsTrue(world.x > min.x && world.x < max.x && world.y > min.y && world.y < max.y, at + " inside the play area");

                // Well clear of every Turkish province.
                for (var c = 0; c < MapCities.All.Length; c++)
                {
                    var km = MapLockedRegions.Km(anchor.Latitude, anchor.Longitude, MapCities.All[c].Latitude, MapCities.All[c].Longitude);
                    Assert.Greater(km, 120d, at + " near " + MapCities.All[c].Id);
                }

                // The nearest country is on the label's continent.
                var nearest = -1;
                var best = double.MaxValue;
                for (var c = 0; c < MapCountryCatalog.All.Length; c++)
                {
                    var km = MapLockedRegions.Km(anchor.Latitude, anchor.Longitude, MapCountryCatalog.All[c].Latitude, MapCountryCatalog.All[c].Longitude);
                    if (km < best)
                    {
                        best = km;
                        nearest = c;
                    }
                }

                var continent = MapCountryCatalog.All[nearest].Continent;
                if (anchor.Region == MapScope.Europe)
                {
                    europe++;
                    Assert.AreEqual(MapCountryCatalog.MapContinent.Europe, continent, at + " " + MapCountryCatalog.All[nearest].Code);
                    Assert.IsTrue(MapLockedRegions.TryLockedCountry(anchor.Latitude, anchor.Longitude, out _), at + " is locked Europe");
                    Assert.Less(anchor.Longitude, MapFrames.TurkeyMinLongitude, at + " west of Türkiye");
                }
                else
                {
                    asia++;
                    Assert.AreEqual(MapScope.Asia, anchor.Region, at);
                    Assert.AreEqual(MapCountryCatalog.MapContinent.Asia, continent, at + " " + MapCountryCatalog.All[nearest].Code);
                    Assert.Greater(anchor.Longitude, 38d, at + " east or south-east of Türkiye");
                }
            }

            Assert.AreEqual(1, europe);
            Assert.AreEqual(2, asia);
        }

        [Test]
        public void Copy_UsesTheRegionMenuNames()
        {
            CollectionAssert.Contains(MapContent.Keys, MapContent.LockedRegionSoon);
            MapRegionLockTests.AssertTable(MapContent.LockedRegionSoon, "{0} · Soon", "{0} · Yakında", "{0} · Bald");
            MapRegionLockTests.AssertTable(MapContent.ViewEurope, "Europe", "Avrupa", "Europa");
            MapRegionLockTests.AssertTable(MapContent.ViewAsia, "Asia", "Asya", "Asien");
            Assert.AreEqual(MapContent.ViewEurope, MapContent.RegionViews[(int)MapScope.Europe]);
            Assert.AreEqual(MapContent.ViewAsia, MapContent.RegionViews[(int)MapScope.Asia]);
            Assert.AreEqual("Avrupa · Yakında", MapLockedRegionLabels.Compose("{0} · Yakında", "Avrupa"));
            Assert.AreEqual("Asia · Soon", MapLockedRegionLabels.Compose("{0} · Soon", "Asia"));
            Assert.AreEqual("Europa · Bald", MapLockedRegionLabels.Compose("{0} · Bald", "Europa"));
            Assert.AreEqual(string.Empty, MapLockedRegionLabels.Compose(string.Empty, "Asya"));
            Assert.AreEqual(string.Empty, MapLockedRegionLabels.Compose("{0} · Bald", null));
        }

        /// <summary>At the opening view each label shows, on its land, inside the free map and off every province.</summary>
        [Test]
        public void OpeningView_ShowsEveryLabelClearOfTheProvinces()
        {
            var screens = new[] { new Vector2(844f, 390f), new Vector2(1920f, 1080f) };
            string[] longest = { "Avrupa · Yakında", "Europe · Soon", "Europa · Bald", "Asya · Yakında", "Asien · Bald" };
            for (var s = 0; s < screens.Length; s++)
            {
                var w = screens[s].x;
                var h = screens[s].y;
                var safe = new Rect(0f, 0f, w, h);
                var point = UiScale.Factor(h);
                MapCameraRig.TurkeyOpening(w / h, w, h, safe, point, out var center, out var size);
                var free = MapPlayArea.FreeMap(w, h, safe, point);
                var scale = MapHudLayout.CanvasScale(w, h);
                var pixels = MapMarkerLayer.LabelFontSize(scale, false) * scale;
                var units = MapMarkerLod.UnitsPerPixel(size, h);
                for (var i = 0; i < MapLockedRegionLabels.Anchors.Length; i++)
                {
                    var anchor = MapLockedRegionLabels.Anchors[i];
                    var world = MapProjection.Project(anchor.Latitude, anchor.Longitude);
                    for (var t = 0; t < longest.Length; t++)
                    {
                        var at = screens[s] + " " + anchor.Region + " " + i + " '" + longest[t] + "'";
                        var textWidth = MapCountryLabels.Width(longest[t], pixels * MapCountryLabels.GlyphFactor);
                        var textHeight = pixels * MapCountryLabels.LineFactor;
                        Assert.IsTrue(MapLockedRegionLabels.TryPlace(world, center, size, w, h, free, textWidth, textHeight, out var placed), at + " shows");
                        var rect = new Rect(placed.x - textWidth * 0.5f, placed.y - textHeight * 0.5f, textWidth, textHeight);
                        Assert.GreaterOrEqual(rect.xMin, free.xMin, at);
                        Assert.LessOrEqual(rect.xMax, free.xMax, at);
                        Assert.GreaterOrEqual(rect.yMin, free.yMin, at);
                        Assert.LessOrEqual(rect.yMax, free.yMax, at);
                        var marker = MapMarkerLod.MarkerHitPixels * 0.25f;
                        for (var c = 0; c < MapCities.All.Length; c++)
                        {
                            var city = MapMarkerLod.ToScreen(MapProjection.Project(MapCities.All[c].Latitude, MapCities.All[c].Longitude), center, units, w, h);
                            var near = new Rect(rect.xMin - marker, rect.yMin - marker, rect.width + marker * 2f, rect.height + marker * 2f);
                            Assert.IsFalse(near.Contains(city), at + " covers " + MapCities.All[c].Id);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Owner, 21 Dec (second and third requests): the play area is 21-51°E, 32.6-45°N. Moved to each edge and
        /// corner, at the opening zoom and at the farthest zoom, a label that shows sits inside the free map, on its
        /// own side of Türkiye, and off every province; one whose land is off the free map waits.
        /// </summary>
        [Test]
        public void PannedToTheEdges_ShownLabelsStayClearOfTheProvinces()
        {
            var screens = new[] { new Vector2(844f, 390f), new Vector2(1920f, 1080f) };
            string[] longest = { "Avrupa · Yakında", "Europe · Soon", "Europa · Bald", "Asya · Yakında", "Asien · Bald" };
            var shown = 0;
            for (var s = 0; s < screens.Length; s++)
            {
                var w = screens[s].x;
                var h = screens[s].y;
                var aspect = w / h;
                var safe = new Rect(0f, 0f, w, h);
                var point = UiScale.Factor(h);
                MapCameraRig.TurkeyOpening(aspect, w, h, safe, point, out var opening, out var openingSize);
                var free = MapPlayArea.FreeMap(w, h, safe, point);
                var scale = MapHudLayout.CanvasScale(w, h);
                var pixels = MapMarkerLayer.LabelFontSize(scale, false) * scale;
                var sizes = new[] { openingSize, MapPlayArea.MaximumOrthographicSize(aspect) };
                for (var z = 0; z < sizes.Length; z++)
                {
                    var size = sizes[z];
                    var units = MapMarkerLod.UnitsPerPixel(size, h);
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        for (var dy = -1; dy <= 1; dy++)
                        {
                            var center = MapPlayArea.Clamp(opening + new Vector2(dx * 1000f, dy * 1000f), size, aspect);
                            for (var i = 0; i < MapLockedRegionLabels.Anchors.Length; i++)
                            {
                                var anchor = MapLockedRegionLabels.Anchors[i];
                                var world = MapProjection.Project(anchor.Latitude, anchor.Longitude);
                                for (var t = 0; t < longest.Length; t++)
                                {
                                    var at = screens[s] + " size " + size + " pan " + dx + "," + dy + " " + anchor.Region + " " + i + " '" + longest[t] + "'";
                                    var textWidth = MapCountryLabels.Width(longest[t], pixels * MapCountryLabels.GlyphFactor);
                                    var textHeight = pixels * MapCountryLabels.LineFactor;
                                    if (!MapLockedRegionLabels.TryPlace(world, center, size, w, h, free, textWidth, textHeight, out var placed))
                                        continue;
                                    shown++;
                                    var rect = new Rect(placed.x - textWidth * 0.5f, placed.y - textHeight * 0.5f, textWidth, textHeight);
                                    Assert.GreaterOrEqual(rect.xMin, free.xMin, at);
                                    Assert.LessOrEqual(rect.xMax, free.xMax, at);
                                    Assert.GreaterOrEqual(rect.yMin, free.yMin, at);
                                    Assert.LessOrEqual(rect.yMax, free.yMax, at);
                                    var marker = MapMarkerLod.MarkerHitPixels * 0.25f;
                                    var near = new Rect(rect.xMin - marker, rect.yMin - marker, rect.width + marker * 2f, rect.height + marker * 2f);
                                    for (var c = 0; c < MapCities.All.Length; c++)
                                    {
                                        var city = MapMarkerLod.ToScreen(MapProjection.Project(MapCities.All[c].Latitude, MapCities.All[c].Longitude), center, units, w, h);
                                        Assert.IsFalse(near.Contains(city), at + " covers " + MapCities.All[c].Id);
                                    }
                                }
                            }
                        }
                    }
                }
            }

            Assert.Greater(shown, 0);
        }

        [Test]
        public void TryPlace_HidesWhatIsOffTheFreeMapAndSlidesInAtTheSides()
        {
            var free = new Rect(8f, 60f, 828f, 284f);
            var center = Vector2.zero;
            const float size = 10f;
            var units = MapMarkerLod.UnitsPerPixel(size, 390f);
            Vector2 World(float x, float y) => new Vector2((x - 422f) * units, (y - 195f) * units);
            Assert.IsTrue(MapLockedRegionLabels.TryPlace(World(400f, 200f), center, size, 844f, 390f, free, 100f, 16f, out var middle));
            Assert.AreEqual(400f, middle.x, 0.01f);
            Assert.IsTrue(MapLockedRegionLabels.TryPlace(World(20f, 200f), center, size, 844f, 390f, free, 100f, 16f, out var west));
            Assert.AreEqual(free.xMin + MapLockedRegionLabels.EdgePixels + 50f, west.x, 0.01f, "slid in from the west edge");
            Assert.IsFalse(MapLockedRegionLabels.TryPlace(World(-200f, 200f), center, size, 844f, 390f, free, 100f, 16f, out _), "its land is off screen");
            Assert.IsFalse(MapLockedRegionLabels.TryPlace(World(400f, 350f), center, size, 844f, 390f, free, 100f, 16f, out _), "under the top chips");
            Assert.IsFalse(MapLockedRegionLabels.TryPlace(World(400f, 50f), center, size, 844f, 390f, free, 100f, 16f, out _), "over the tab bar");

            // A label that would cover a province's marker waits (slid in from the side at the play area's edges).
            var bingol = MapProjection.Project(38.885d, 40.498d);
            Assert.IsFalse(MapLockedRegionLabels.TryPlace(bingol, bingol, size, 844f, 390f, free, 100f, 16f, out _), "on Bingöl");
        }

        [Test]
        public void NeighbourLand_IsTintedTowardsTheGroundTone()
        {
            var tint = MapRegionalRelief.OutsideTint;
            Assert.AreEqual(MapHudPalette.Ground.r, tint.r, 0.0001f);
            Assert.AreEqual(MapHudPalette.Ground.g, tint.g, 0.0001f);
            Assert.AreEqual(MapHudPalette.Ground.b, tint.b, 0.0001f);
            Assert.Greater(tint.a, 0.15f, "visibly darker");
            Assert.LessOrEqual(tint.a, 0.45f, "only a little darker");
            Assert.Less(tint.r + tint.g + tint.b, 0.3f, "the tone is dark");

            // Darken only: the ground is lighter than the baked ocean on every channel, so the sea keeps its colour.
            Assert.Greater(tint.r, 4f / 255f);
            Assert.Greater(tint.g, 12f / 255f);
            Assert.Greater(tint.b, 22f / 255f);
            Assert.AreEqual(MapHudPalette.InkMuted.r, MapLockedRegionLabels.Ink.r, 0.0001f);
            Assert.AreEqual(MapLockedRegionLabels.InkAlpha, MapLockedRegionLabels.Ink.a, 0.0001f);
        }

        [Test]
        public void ReliefShader_TintsOnlyOutsideTurkey()
        {
            Assert.Greater(MapRegionalRelief.OutsideDim, 0.15f, "visibly darker");
            Assert.LessOrEqual(MapRegionalRelief.OutsideDim, 0.45f, "only a little darker");
            var shader = File.ReadAllText(Path.Combine("Assets", "Game", "Map", "MapRegionalRelief.shader"));
            StringAssert.Contains("_OutsideTint (\"Outside Turkey Tint\", Color) = (0, 0, 0, 0)", shader);
            StringAssert.Contains("half4 _OutsideTint;", shader);
            StringAssert.Contains("global.rgb = min(global.rgb, lerp(global.rgb, _OutsideTint.rgb, _OutsideTint.a * (1.0h - turkey)));", shader);
            var presenter = File.ReadAllText(Path.Combine("Assets", "Game", "Map", "MapRegionalReliefPresenter.cs"));
            StringAssert.Contains("runtime.SetColor(\"_OutsideTint\", MapRegionalRelief.OutsideTint);", presenter);
        }
    }
}
