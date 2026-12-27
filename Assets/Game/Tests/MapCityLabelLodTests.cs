using LogistiCore.Map;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// İ2 zoom-dependent city names (<see cref="MapCityLabelLod"/>): at the Türkiye framing only tiers 1–2 and the
    /// facility city name; tiers 3 and 4 join as the camera zooms in, with hysteresis so the band doesn't flicker;
    /// placed names never overlap and stay inside the viewport at three phone/desktop resolutions; the same view
    /// places the same names on the same sides; placement allocates nothing. Also the locked-Europe tap tag.
    /// </summary>
    public sealed class MapCityLabelLodTests
    {
        static readonly Vector2[] Resolutions = { new Vector2(1920f, 1080f), new Vector2(2532f, 1170f), new Vector2(844f, 390f) };

        static float TurkeyFrame(float aspect, out Vector2 center)
        {
            MapFrames.Turkey(out var min, out var max);
            MapViewMath.Fit(min, max, aspect, MapFrames.TurkeyFocusPadding, out center, out var size);
            return size;
        }

        [Test]
        public void MaxTier_OpensSmallerCitiesAsTheCameraZoomsIn()
        {
            const float frame = 10f;
            Assert.AreEqual(2, MapCityLabelLod.MaxTier(frame, frame, 2), "Türkiye framing: tiers 1–2.");
            Assert.AreEqual(2, MapCityLabelLod.MaxTier(frame * 1.5f, frame, 2));
            Assert.AreEqual(3, MapCityLabelLod.MaxTier(frame * 0.70f, frame, 2));
            Assert.AreEqual(4, MapCityLabelLod.MaxTier(frame * 0.46f, frame, 2), "Closest zoom: all 81.");

            // Hysteresis: at the band edge the answer holds the side it came from.
            var edge = frame * MapCityLabelLod.Tier3Share;
            Assert.AreEqual(3, MapCityLabelLod.MaxTier(edge * 1.03f, frame, 3));
            Assert.AreEqual(2, MapCityLabelLod.MaxTier(edge * 0.97f, frame, 2));
            Assert.AreEqual(2, MapCityLabelLod.MaxTier(edge * 1.10f, frame, 3));
            Assert.AreEqual(3, MapCityLabelLod.MaxTier(edge * 0.90f, frame, 2));

            Assert.IsTrue(MapCityLabelLod.TierShows(2, false, 2));
            Assert.IsFalse(MapCityLabelLod.TierShows(3, false, 2));
            Assert.IsTrue(MapCityLabelLod.TierShows(4, true, 2), "The facility city always names.");
        }

        [Test]
        public void MaxTier_IsStableWhileThePinchWobbles()
        {
            const float frame = 10f;
            var edge = frame * MapCityLabelLod.Tier3Share;
            var tier = 2;
            var changes = 0;
            for (var i = 0; i < 200; i++)
            {
                var size = edge * (1f + 0.03f * Mathf.Sin(i * 0.7f));
                var next = MapCityLabelLod.MaxTier(size, frame, tier);
                if (next != tier)
                    changes++;
                tier = next;
            }

            Assert.LessOrEqual(changes, 1, "A ±3% wobble around the edge changes the band at most once.");
        }

        [Test]
        public void PriorityOrder_PutsTheFacilityThenTiersThenPopulation()
        {
            var order = new int[MapCities.All.Length];
            MapCityLabelLod.PriorityOrder(MapCities.All, "tr-05-amasya", order);
            Assert.AreEqual(MapCities.IndexOf("tr-05-amasya"), order[0]);
            Assert.AreEqual(MapCities.IndexOf("tr-34-istanbul"), order[1], "Largest tier-1 city next.");
            for (var i = 2; i < order.Length; i++)
            {
                var a = MapCities.All[order[i - 1]];
                var b = MapCities.All[order[i]];
                Assert.IsTrue(a.Tier < b.Tier || (a.Tier == b.Tier && a.Population >= b.Population), a.Id + " before " + b.Id);
            }

            MapCityLabelLod.PriorityOrder(MapCities.All, "ankara", order);
            Assert.AreEqual(MapCities.IndexOf("tr-06-ankara"), order[0], "Old facility ids work.");
        }

        [Test]
        public void Place_NoOverlapInsideTheViewportAtThreeResolutions()
        {
            foreach (var resolution in Resolutions)
            {
                var aspect = resolution.x / resolution.y;
                var frame = TurkeyFrame(aspect, out var turkey);
                Assert.IsTrue(MapCities.TryGet("tr-06-ankara", out var ankara));
                var closeCenter = MapProjection.Project(ankara.Latitude, ankara.Longitude);
                var views = new[] { (frame, turkey), (frame * 0.7f, closeCenter), (frame * 0.46f, closeCenter) };
                foreach (var (size, center) in views)
                {
                    var labels = new Labels(resolution, size, center, frame, "tr-05-amasya");
                    labels.Run();
                    var opened = 0;
                    for (var i = 0; i < labels.Count; i++)
                    {
                        if (!labels.Open[i])
                            continue;
                        opened++;
                        Assert.IsTrue(labels.Eligible[i], MapCities.All[i].Id);
                        Assert.IsTrue(MapCityLabelLod.Inside(labels.Center[i], labels.Half[i], labels.Viewport),
                            MapCities.All[i].Id + " inside " + resolution + " size " + size);
                        for (var j = i + 1; j < labels.Count; j++)
                        {
                            if (labels.Open[j])
                            {
                                Assert.IsFalse(MapCityLabelLod.Overlap(labels.Center[i], labels.Half[i], labels.Center[j], labels.Half[j]),
                                    MapCities.All[i].Id + " / " + MapCities.All[j].Id + " at " + resolution + " size " + size);
                            }
                        }
                    }

                    Assert.Greater(opened, 0, resolution + " size " + size);
                    if (size >= frame)
                    {
                        for (var i = 0; i < labels.Count; i++)
                        {
                            if (labels.Open[i])
                            {
                                Assert.IsTrue(MapCities.All[i].Tier <= 2 || MapCities.All[i].Id == "tr-05-amasya",
                                    MapCities.All[i].Id + " is too small for the Türkiye framing.");
                            }
                        }

                        Assert.IsTrue(labels.Open[MapCities.IndexOf("tr-34-istanbul")], "İstanbul names at " + resolution);
                        Assert.IsTrue(labels.Open[MapCities.IndexOf("tr-06-ankara")], "Ankara names at " + resolution);
                    }
                    else if (size <= frame * 0.5f)
                    {
                        var small = false;
                        for (var i = 0; i < labels.Count; i++)
                            small |= labels.Open[i] && MapCities.All[i].Tier == 4;
                        Assert.IsTrue(small, "Tier-4 names show at the closest zoom at " + resolution);
                    }
                }
            }
        }

        [Test]
        public void Place_SameViewGivesTheSameLabels()
        {
            var resolution = Resolutions[0];
            var frame = TurkeyFrame(resolution.x / resolution.y, out var turkey);
            var labels = new Labels(resolution, frame * 0.7f, turkey, frame, "");
            labels.Run();
            var open = (bool[])labels.Open.Clone();
            var center = (Vector2[])labels.Center.Clone();
            var side = (int[])labels.Side.Clone();
            for (var repeat = 0; repeat < 5; repeat++)
            {
                labels.Run();
                CollectionAssert.AreEqual(open, labels.Open);
                CollectionAssert.AreEqual(center, labels.Center);
                CollectionAssert.AreEqual(side, labels.Side);
            }

            // A one-pixel pan keeps every name on its side (no flicker while dragging).
            labels.Shift(new Vector2(1f, 0f));
            labels.Run();
            for (var i = 0; i < labels.Count; i++)
            {
                if (open[i] && labels.Open[i])
                    Assert.AreEqual(side[i], labels.Side[i], MapCities.All[i].Id);
            }
        }

        [Test]
        public void Place_TheHomeCityStepsOutFromUnderARoadEvent_WhereAnotherCityHides()
        {
            var screen = new[] { new Vector2(400f, 200f) };
            var half = new[] { new Vector2(30f, 9f) };
            var order = new[] { 0 };
            var reach = new[] { 10f };
            var side = new[] { -1 };
            var open = new bool[1];
            var center = new Vector2[1];
            var view = new Rect(0f, 0f, 844f, 390f);
            // An event's icon on the city itself, wider than the name's usual distance.
            var icon = new[] { new Rect(400f - 17f, 200f - 17f, 34f, 34f) };
            MapCityLabelLod.Place(1, screen, new[] { true }, half, -1, order, view, side, open, center, icon, 1, 12f, reach);
            Assert.IsFalse(open[0], "no clear place beside its dot");
            MapCityLabelLod.Place(1, screen, new[] { true }, half, -1, order, view, side, open, center, icon, 1, 12f, reach, 0);
            Assert.IsTrue(open[0], "the player's own city is named, one step further out");
            var name = new Rect(center[0] - half[0], half[0] * 2f);
            Assert.IsFalse(name.Overlaps(icon[0]), "clear of the icon");
            Assert.Less((center[0] - screen[0]).magnitude, 80f, "and still beside its dot");
            MapCityLabelLod.Place(1, screen, new[] { true }, half, -1, order, view, side, open, center, icon, 0, 12f, reach, 0);
            Assert.AreEqual(200f + 10f + 9f, center[0].y, 0.01f, "the event gone: back above the dot");
        }

        [Test]
        public void Place_DoesNotAllocate()
        {
            var resolution = Resolutions[2];
            var frame = TurkeyFrame(resolution.x / resolution.y, out var turkey);
            var labels = new Labels(resolution, frame * 0.46f, turkey, frame, "tr-05-amasya");
            labels.Run();
            Assert.That(() =>
            {
                for (var i = 0; i < 20; i++)
                    labels.Run();
            }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void LockedHint_TapOnEuropeShowsTheTagAndTürkiyeDoesNot()
        {
            var cameraObject = new GameObject("LockedHintCamera", typeof(Camera));
            var item = new GameObject(MapLockedHint.ObjectName, typeof(RectTransform));
            try
            {
                var camera = cameraObject.GetComponent<Camera>();
                camera.orthographic = true;
                camera.orthographicSize = 10f;
                camera.aspect = 16f / 9f;
                camera.pixelRect = new Rect(0f, 0f, 1920f, 1080f);
                var sofia = MapProjection.Project(42.70d, 23.32d);
                cameraObject.transform.position = new Vector3(sofia.x, sofia.y, MapCameraRig.CameraZ);
                var hint = MapLockedHint.Create(item, camera);
                var middle = new Vector2(camera.pixelWidth * 0.5f, camera.pixelHeight * 0.5f);
                Assert.IsTrue(hint.Tap(middle));
                Assert.AreEqual("BGR", MapCountryCatalog.All[hint.ShownCountry].Code);
                Assert.IsTrue(hint.Showing);
                hint.Tick(MapLockedHint.TapSeconds + 0.1f, 1920, 1080);

                var ankara = MapProjection.Project(39.93d, 32.86d);
                cameraObject.transform.position = new Vector3(ankara.x, ankara.y, MapCameraRig.CameraZ);
                Assert.IsFalse(hint.Tap(middle), "Türkiye is open.");
                hint.Tick(MapLockedHint.ViewCheckSeconds + 0.01f, 1920, 1080);
                Assert.IsFalse(hint.Showing, "No tag over Türkiye.");

                Assert.That(() =>
                {
                    for (var i = 0; i < 20; i++)
                        hint.Tick(0.1f, 1920, 1080);
                }, Is.Not.AllocatingGCMemory());
            }
            finally
            {
                Object.DestroyImmediate(item);
                Object.DestroyImmediate(cameraObject);
            }
        }

        /// <summary>The marker layer's label inputs for one view, with name plates sized from the name length.</summary>
        sealed class Labels
        {
            public readonly int Count = MapCities.All.Length;
            public readonly Vector2[] Screen;
            public readonly bool[] Eligible;
            public readonly Vector2[] Half;
            public readonly int[] Order;
            public readonly int[] Side;
            public readonly bool[] Open;
            public readonly Vector2[] Center;
            public readonly Rect Viewport;

            public Labels(Vector2 resolution, float size, Vector2 cameraCenter, float frame, string facility)
            {
                Screen = new Vector2[Count];
                Eligible = new bool[Count];
                Half = new Vector2[Count];
                Order = new int[Count];
                Side = new int[Count];
                Open = new bool[Count];
                Center = new Vector2[Count];
                Viewport = new Rect(0f, 0f, resolution.x, resolution.y);
                var units = MapMarkerLod.UnitsPerPixel(size, resolution.y);
                var maxTier = MapCityLabelLod.MaxTier(size, frame, 2);
                var facilityIndex = MapCities.IndexOf(facility);
                var font = Mathf.Max(11f, resolution.y / 60f);
                for (var i = 0; i < Count; i++)
                {
                    var city = MapCities.All[i];
                    Screen[i] = MapMarkerLod.ToScreen(MapProjection.Project(city.Latitude, city.Longitude), cameraCenter, units, resolution.x, resolution.y);
                    Eligible[i] = MapCityLabelLod.TierShows(city.Tier, i == facilityIndex, maxTier)
                        && Viewport.Contains(Screen[i]);
                    Half[i] = new Vector2((city.NameEn.Length * font * 0.58f + 16f) * 0.5f, (font + 8f) * 0.5f);
                    Side[i] = -1;
                }

                MapCityLabelLod.PriorityOrder(MapCities.All, facility, Order);
            }

            public void Shift(Vector2 pixels)
            {
                for (var i = 0; i < Count; i++)
                    Screen[i] += pixels;
            }

            public void Run()
            {
                MapCityLabelLod.Place(Count, Screen, Eligible, Half, -1, Order, Viewport, Side, Open, Center);
            }
        }
    }
}
