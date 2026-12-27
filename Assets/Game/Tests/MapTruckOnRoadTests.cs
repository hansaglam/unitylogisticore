using System;
using System.Globalization;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner feedback fb8 2, trucks on the road: every active delivery's truck stands where the backend's times put
    /// it (the plan's per-node times, else start and expected arrival) along the route geometry, keeps one on-screen
    /// size, stays on its road and goes quiet under a city name, takes a touch-sized tap that opens a small card
    /// ("plate · driver", "Ankara → Yalova", "Varışa 12 dk (17:42)"), moves in steps on Effects Low and allocates
    /// nothing per frame. The route demo's deliveries show too.
    /// </summary>
    public sealed class MapTruckOnRoadTests
    {
        static readonly DateTime Start = new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);

        GameObject _cameraObject;
        GameObject _layerObject;
        GameObject _cardObject;
        MapRouteLayer _layer;
        Camera _camera;
        DateTime _now;
        Func<string, string> _resolve;

        [SetUp]
        public void SetUp()
        {
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            _now = Start;
            MapDispatchDemo.UseClockForTests(() => _now);
            _cameraObject = new GameObject("TruckTestCamera", typeof(Camera));
            _cameraObject.hideFlags = HideFlags.DontSave;
            _camera = _cameraObject.GetComponent<Camera>();
            _camera.orthographic = true;
            _camera.orthographicSize = 12f;
            _layerObject = new GameObject(MapRouteLayer.ObjectName);
            _layerObject.hideFlags = HideFlags.DontSave;
            _layer = MapRouteLayer.Create(_layerObject, _camera);
            _layer.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.High);
            _layer.Clock = () => _now;
            _resolve = MapDispatchCard.Resolve;
            MapDispatchCard.Resolve = key => key;
        }

        [TearDown]
        public void TearDown()
        {
            if (_cardObject != null)
                Object.DestroyImmediate(_cardObject);
            if (_layerObject != null)
                Object.DestroyImmediate(_layerObject);
            if (_cameraObject != null)
                Object.DestroyImmediate(_cameraObject);
            MapDispatch.ResetForTests();
            MapDispatchDemo.UseClockForTests(null);
            MapJobsEquipmentSelection.Clear();
            MapRoadEventsStore.ClearDemo();
            MapRoadDeliveryStore.ClearOverride();
            MapDispatchCard.Resolve = _resolve;
        }

        static string Iso(DateTime utc)
        {
            return utc.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
        }

        static MapRoadDeliveryItem Timed(string id, string origin, string destination, DateTime start, DateTime arrival, bool ready = false)
        {
            return new MapRoadDeliveryItem(
                id, "c-" + id, MapRoadLifecycle.Active, origin, destination, MapDispatchDemo.TruckA, Iso(arrival), ready,
                startedAt: Iso(start), driverId: MapDispatchDemo.DriverA);
        }

        [Test]
        public void Truck_StandsWhereTheBackendTimesPutItAlongItsRoute()
        {
            var item = Timed("dl_t", "ankara", "istanbul", Start, Start.AddMinutes(40));
            _now = Start.AddMinutes(10);
            _layer.Sync(MapRoadDeliverySnapshot.Fixture(MapRoadDeliveryStatus.Ready, new[] { item }));
            Assert.AreEqual(1, _layer.RouteCount);
            Assert.IsTrue(_layer.SlotTimed(0), "a delivery with backend times follows them");
            _layer.Tick(MapRouteLayer.DrawSeconds * 2f);
            Assert.AreEqual(0.25f, _layer.SlotShare(0), 1e-3f, "10 of 40 minutes: a quarter of the way");
            var expected = MapRouteMesh.PointAt(Points(0), Cumulative(0), _layer.SlotPointCount(0), 0.25f, out _);
            var at = _layer.SlotVehicle(0).transform.localPosition;
            Assert.AreEqual(expected.x, at.x, 1e-3f);
            Assert.AreEqual(expected.y, at.y, 1e-3f);

            _now = Start.AddMinutes(30);
            _layer.Tick(1f / 60f);
            Assert.AreEqual(0.75f, _layer.SlotShare(0), 1e-3f, "the truck moves with the backend clock, not a loop");

            // The backend says it can be collected: it waits at the destination.
            _layer.Sync(MapRoadDeliverySnapshot.Fixture(MapRoadDeliveryStatus.Ready, new[] { Timed("dl_t", "ankara", "istanbul", Start, Start.AddMinutes(40), true) }));
            _layer.Tick(1f / 60f);
            Assert.AreEqual(1f, _layer.SlotShare(0));
            Assert.AreEqual(MapDispatchDemo.TruckA, _layer.SlotTruck(0));
            Assert.AreEqual(MapDispatchDemo.DriverA, _layer.SlotDriver(0));
        }

        [Test]
        public void Truck_RidesTheDrawingHeadButNeverRunsAheadOfIt()
        {
            _now = Start.AddMinutes(36);
            _layer.Sync(MapRoadDeliverySnapshot.Fixture(MapRoadDeliveryStatus.Ready, new[] { Timed("dl_h", "ankara", "izmir", Start, Start.AddMinutes(40)) }));
            _layer.Tick(MapRouteLayer.DrawSeconds * 0.25f);
            Assert.Less(_layer.SlotFill(0), 1f);
            var head = UiFeel.EaseInOutCubic(_layer.SlotFill(0));
            var expected = MapRouteMesh.PointAt(Points(0), Cumulative(0), _layer.SlotPointCount(0), head, out _);
            Assert.AreEqual(expected.x, _layer.SlotVehicle(0).transform.localPosition.x, 1e-3f, "waits at the head while the line draws in");
            _layer.Tick(MapRouteLayer.DrawSeconds * 2f);
            Assert.AreEqual(0.9f, _layer.SlotShare(0), 1e-3f);
        }

        [Test]
        public void DemoDelivery_ShowsAndFollowsTheNodeTimesOfItsNetworkRoute()
        {
            MapDispatchDemo.Begin();
            Depart(MapDispatchDemo.JobYalova);
            var road = MapDispatch.Road;
            Assert.AreEqual(1, road.Items.Length);
            var delivery = road.Items[0];
            Assert.IsTrue(delivery.Route.HasEdges);
            Assert.AreEqual(delivery.Route.NodeIds.Length, delivery.Plan.NodeTimes.Length);
            Assert.IsFalse(string.IsNullOrEmpty(delivery.StartedAt), "the demo gives its start like the backend");
            Assert.AreEqual(MapDispatchDemo.DriverA, delivery.DriverId);

            _layer.Sync(MapDispatch.Road);
            Assert.AreEqual(1, _layer.RouteCount, "the route demo's truck shows on the map");
            Assert.IsTrue(_layer.SlotTimed(0));
            Assert.Greater(_layer.SlotPointCount(0), 2, "drawn along the corridors");
            _layer.Tick(MapRouteLayer.DrawSeconds * 2f);
            Assert.AreEqual(0f, _layer.SlotShare(0), 1e-4f, "just departed: at the origin");

            // Half the leg's time: the demo's node times are spread evenly over the nodes.
            Assert.IsTrue(MapCountdownCopy.TryUtc(delivery.ExpectedArrivalAt, out var arrival));
            _now = Start.AddTicks((arrival - Start).Ticks / 2);
            _layer.Tick(1f / 60f);
            var share = _layer.SlotShare(0);
            Assert.That(share, Is.InRange(0.05f, 0.95f), "on the way");
            var nodes = delivery.Route.NodeIds.Length;
            var middle = (nodes - 1) / 2f;
            var points = new Vector2[MapRoadNetwork.MaxRoutePoints];
            var marks = new int[nodes];
            var count = MapRoadNetwork.AssembleWorldRoute(delivery.Route.NodeIds, delivery.Route.EdgeIds, points, marks);
            Assert.AreEqual(_layer.SlotPointCount(0), count);
            var cumulative = new float[count];
            var total = MapRouteMesh.Measure(points, cumulative, count);
            var low = Mathf.FloorToInt(middle);
            var high = Mathf.CeilToInt(middle);
            var expected = Mathf.Lerp(cumulative[marks[low]] / total, cumulative[marks[high]] / total, middle - low);
            Assert.AreEqual(expected, share, 1e-3f, "between the two nodes whose times bracket now");
            Assert.AreEqual(0, marks[0]);
            Assert.AreEqual(count - 1, marks[nodes - 1]);

            _now = arrival.AddSeconds(1);
            _layer.Tick(1f / 60f);
            Assert.AreEqual(1f, _layer.SlotShare(0), 1e-4f);
        }

        [Test]
        public void Low_StillShowsTheTruckAndMovesItInSteps()
        {
            _layer.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.Low);
            _now = Start.AddMinutes(10);
            _layer.Sync(MapRoadDeliverySnapshot.Fixture(MapRoadDeliveryStatus.Ready, new[] { Timed("dl_low", "ankara", "istanbul", Start, Start.AddMinutes(40)) }));
            _layer.Tick(0f);
            Assert.AreEqual(1f, _layer.SlotFill(0), "no draw-in on Low");
            Assert.AreEqual(0.25f, _layer.SlotShare(0), 1e-3f, "placed by the backend times at once");
            Assert.IsTrue(_layer.SlotVehicle(0).gameObject.activeSelf && _layer.SlotVehicle(0).enabled, "still visible on Low");

            _now = Start.AddMinutes(20);
            _layer.Tick(1f);
            Assert.AreEqual(0.25f, _layer.SlotShare(0), 1e-3f, "no smooth motion between steps");
            _layer.Tick(MapRouteLayer.LowStepSeconds);
            Assert.AreEqual(0.5f, _layer.SlotShare(0), 1e-3f, "one step later it jumps to its place");

            _layer.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.High);
            _now = Start.AddMinutes(30);
            _layer.Tick(1f / 60f);
            Assert.AreEqual(0.75f, _layer.SlotShare(0), 1e-3f, "High follows every frame again");
        }

        [Test]
        public void Truck_KeepsOneScreenSizeAtEveryZoomAndOnEveryScreen()
        {
            _layer.Sync(MapRoadDeliverySnapshot.Fixture(MapRoadDeliveryStatus.Ready, new[] { Timed("dl_s", "ankara", "istanbul", Start, Start.AddMinutes(40)) }));
            _layer.Tick(1f);
            foreach (var screen in new[] { new Vector2(844f, 390f), new Vector2(1920f, 1080f), new Vector2(2868f, 1320f) })
            {
                foreach (var ortho in new[] { 3f, 12f, 40f })
                {
                    _layer.Place(Vector2.zero, ortho, screen.x, screen.y, null, 0);
                    Assert.IsTrue(_layer.SlotTruckPicture(0), "our own truck, not an icon");
                    var length = MapTruckSheet.Length * _layer.SlotVehicle(0).transform.localScale.x;
                    var points = length / MapMarkerLod.UnitsPerPixel(ortho, screen.y) / MapCommandLayout.PointScale(screen.x, screen.y);
                    Assert.AreEqual(_layer.SlotVehicle(0).transform.localScale, _layer.SlotTrailer(0).transform.localScale);
                    Assert.AreEqual(MapRouteLayer.TruckPoints, points, 0.05f, screen + " at size " + ortho);
                }
            }
        }

        [Test]
        public void Place_StaysOnTheRoadAndGoesQuietUnderACityName()
        {
            _layer.Sync(MapRoadDeliverySnapshot.Fixture(MapRoadDeliveryStatus.Ready, new[] { Timed("dl_y", "ankara", "istanbul", Start, Start.AddMinutes(40)) }));
            _now = Start.AddMinutes(20);
            _layer.Tick(MapRouteLayer.DrawSeconds * 2f);
            var centre = _layer.SlotBase(0);
            _layer.Place(centre, 4f, 1920f, 1080f, null, 0);
            var screen = new Vector2(960f, 540f);
            var point = MapCommandLayout.PointScale(1920f, 1080f);
            Assert.AreEqual(0, _layer.HitAt(screen, centre, 4f, 1920f, 1080f), "the truck takes a tap on its centre");
            Assert.AreEqual(0, _layer.HitAt(screen + new Vector2((MapRouteLayer.HitRadiusPoints - 2f) * point, 0f), centre, 4f, 1920f, 1080f), "a touch-sized target");
            Assert.AreEqual(-1, _layer.HitAt(screen + new Vector2((MapRouteLayer.HitRadiusPoints + 10f) * point, 0f), centre, 4f, 1920f, 1080f));

            // Owner, 25 Dec: the truck never leaves its road. Under a city name it goes quiet and the name's tap wins.
            var name = new[] { new Rect(930f, 525f, 60f, 30f) };
            _layer.Place(centre, 4f, 1920f, 1080f, name, 1);
            Assert.IsTrue(_layer.SlotYielded(0));
            var stands = _layer.SlotVehicle(0).transform.localPosition;
            Assert.AreEqual(centre.x, stands.x, 1e-4f, "still on its road");
            Assert.AreEqual(centre.y, stands.y, 1e-4f);
            Assert.AreEqual(-1, _layer.HitAt(screen, centre, 4f, 1920f, 1080f), "the name takes the tap");
            _layer.Tick(MapRouteLayer.NameFadeSeconds);
            Assert.AreEqual(MapRouteLayer.UnderNameAlpha, _layer.SlotVehicle(0).color.a, 1e-3f);
            Assert.AreEqual(MapRouteLayer.UnderNameAlpha, _layer.SlotTrailer(0).color.a, 1e-3f);

            _layer.Place(centre, 4f, 1920f, 1080f, null, 0);
            Assert.IsFalse(_layer.SlotYielded(0));
            _layer.Tick(MapRouteLayer.NameFadeSeconds);
            Assert.AreEqual(1f, _layer.SlotVehicle(0).color.a, 1e-3f, "it comes back once the name is out of the way");
            Assert.AreEqual(0, _layer.HitAt(screen, centre, 4f, 1920f, 1080f));
        }

        [Test]
        public void Trailer_FollowsTheCabRoundACorner()
        {
            // East, then north: through the corner the cab is always further round than the trailer it pulls.
            var slot = _layer.ShowPath("corner", new[] { new Vector2(0f, 0f), new Vector2(10f, 0f), new Vector2(10f, 10f) });
            _layer.Tick(MapRouteLayer.DrawSeconds * 2f);
            _layer.SetShare(slot, 0.25f);
            _layer.Place(Vector2.zero, 12f, 1920f, 1080f, null, 0);
            Assert.AreEqual(MapTruckSheet.Headings / 4, _layer.SlotCabHeading(slot), "straight on: east");
            Assert.AreEqual(MapTruckSheet.Headings / 4, _layer.SlotTrailerHeading(slot));
            Assert.AreEqual(_layer.SlotVehicle(slot).transform.localPosition.x, _layer.SlotTrailer(slot).transform.localPosition.x, 1e-5f, "coupled");
            _layer.SetShare(slot, 0.525f);
            _layer.Place(Vector2.zero, 12f, 1920f, 1080f, null, 0);
            Assert.Less(_layer.SlotCabHeading(slot), 4, "the cab is all but round the corner");
            Assert.Greater(_layer.SlotTrailerHeading(slot), _layer.SlotCabHeading(slot) + 2, "the trailer is not, yet");
            _layer.SetShare(slot, 0.9f);
            _layer.Place(Vector2.zero, 12f, 1920f, 1080f, null, 0);
            Assert.AreEqual(0, _layer.SlotTrailerHeading(slot), "now it is");
        }

        [Test]
        public void ColdLoad_RidesInTheColdTrailer()
        {
            var warm = Timed("dl_w", "ankara", "istanbul", Start, Start.AddMinutes(40));
            var cold = new MapRoadDeliveryItem("dl_c", "c", MapRoadLifecycle.Active, "ankara", "istanbul", MapDispatchDemo.TruckB, Iso(Start.AddMinutes(40)), false, startedAt: Iso(Start), cold: true);
            _now = Start.AddMinutes(20);
            _layer.Sync(MapRoadDeliverySnapshot.Fixture(MapRoadDeliveryStatus.Ready, new[] { warm, cold }));
            _layer.Tick(MapRouteLayer.DrawSeconds * 2f);
            Assert.AreSame(MapTruckSheet.Trailer(_layer.SlotTrailerHeading(0), false), _layer.SlotTrailer(0).sprite);
            Assert.AreSame(MapTruckSheet.Trailer(_layer.SlotTrailerHeading(1), true), _layer.SlotTrailer(1).sprite);
        }

        [Test]
        public void Card_ShowsPlateDriverRouteAndArrivalCountdown()
        {
            MapDispatchCard.Resolve = key =>
            {
                if (key == OpsContent.CountdownArrival)
                    return "Varışa {0}";
                if (key == OpsContent.CountdownArrivalClock)
                    return "{0} ({1})";
                if (key == OpsContent.FleetKindTruck)
                    return "Kamyon";
                return key;
            };
            MapDispatchDemo.Begin();
            var fleet = MapDispatchDemo.Fleet;
            var identity = MapTruckCard.Identity(fleet, MapDispatchDemo.TruckA, MapDispatchDemo.DriverA);
            Assert.AreEqual(MapDispatchDemo.PlateA + " · " + MapDispatchDemo.DriverNameA, identity, "the backend's plate and driver name");
            Assert.AreEqual("Kamyon", MapTruckCard.Identity(MapFleetSnapshot.Unconfigured(), "t9", ""), "no fleet read: the generic label");
            Assert.AreEqual("Kamyon · " + MapDispatchDemo.DriverNameB, MapTruckCard.Identity(fleet, "unknown", MapDispatchDemo.DriverB));

            var route = MapTruckCard.Route("tr-06-ankara", "tr-77-yalova");
            StringAssert.Contains(" → ", route);
            Assert.IsTrue(MapCities.TryGet("tr-06-ankara", out var ankara));
            StringAssert.StartsWith(MapCities.Name(ankara, LocaleService.CurrentCode), route);

            var arrival = DateTime.UtcNow.AddMinutes(12).AddSeconds(30);
            var copy = MapTruckCard.Copy(fleet, MapDispatchDemo.TruckA, MapDispatchDemo.DriverA, "tr-06-ankara", "tr-77-yalova", Iso(arrival));
            var lines = copy.Split('\n');
            Assert.AreEqual(3, lines.Length, copy);
            Assert.AreEqual(identity, lines[0]);
            Assert.AreEqual(route, lines[1]);
            StringAssert.StartsWith("Varışa ", lines[2]);
            var clock = LocalizedFormatting.GameClockTime(arrival, LocaleService.CurrentCulture);
            StringAssert.EndsWith("(" + clock + ")", lines[2], "the Türkiye clock time, never the raw UTC time");
            StringAssert.DoesNotContain(arrival.Year.ToString(CultureInfo.InvariantCulture), lines[2], "no raw ISO time");
            Assert.AreEqual(2, MapTruckCard.Copy(fleet, MapDispatchDemo.TruckA, "", "tr-06-ankara", "tr-77-yalova", "").Split('\n').Length, "no arrival time: no countdown line");
        }

        [Test]
        public void TapOnTruck_OpensTheCardWithItsCopy()
        {
            MapDispatchDemo.Begin();
            Depart(MapDispatchDemo.JobYalova);
            _layer.Sync(MapDispatch.Road);
            _now = Start.AddMinutes(1);
            _layer.Tick(MapRouteLayer.DrawSeconds * 2f);
            var centre = _layer.SlotBase(0);
            _layer.Place(centre, 4f, 1920f, 1080f, null, 0);
            _cardObject = new GameObject(MapTruckCard.ObjectName, typeof(RectTransform));
            _cardObject.hideFlags = HideFlags.DontSave;
            var card = MapTruckCard.Create(_cardObject, _camera);
            Assert.IsFalse(card.Tap(_layer, new Vector2(100f, 100f), centre, 4f, 1920f, 1080f), "a tap away from the truck");
            Assert.IsFalse(card.Showing);
            Assert.IsTrue(card.Tap(_layer, new Vector2(960f, 540f), centre, 4f, 1920f, 1080f));
            Assert.IsTrue(card.Showing);
            StringAssert.StartsWith(MapDispatchDemo.PlateA + " · " + MapDispatchDemo.DriverNameA, card.CopyText);
            Assert.AreEqual(UiIcons.Get(UiIcons.Truck), card.IconSprite, "Material Symbols local_shipping");
            card.Tick(MapTruckCard.ShowSeconds + 1f, 1920, 1080);
            Assert.IsFalse(card.Showing, "it fades away");
        }

        [Test]
        public void Trucks_AreFullOnlyClearOfCityNamesOnPhoneAndDesktop()
        {
            var scene = EditorSceneManager.OpenScene(AppNavigation.MapScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                MapDispatchDemo.Begin();
                Depart(MapDispatchDemo.JobYalova);
                var items = new[]
                {
                    MapDispatch.Road.Items[0],
                    Timed("dl_ist", "tr-06-ankara", "tr-34-istanbul", Start, Start.AddMinutes(60)),
                    Timed("dl_izm", "tr-06-ankara", "tr-35-izmir", Start, Start.AddMinutes(60)),
                    Timed("dl_kay", "tr-06-ankara", "tr-38-kayseri", Start, Start.AddMinutes(60))
                };
                Camera camera = null;
                MapMarkerLayer markers = null;
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (camera == null)
                        camera = root.GetComponentInChildren<Camera>(true);
                    if (markers == null)
                        markers = root.GetComponentInChildren<MapMarkerLayer>(true);
                }

                Assert.IsNotNull(camera);
                Assert.IsNotNull(markers);
                var labels = new Rect[MapRouteLayer.MaxLabelRects];
                foreach (var screen in new[] { new Vector2Int(844, 390), new Vector2Int(1920, 1080) })
                {
                    var label = screen.x + "x" + screen.y;
                    camera.orthographic = true;
                    camera.aspect = screen.x / (float)screen.y;
                    MapFrames.Turkey(out var min, out var max);
                    MapViewMath.Fit(min, max, camera.aspect, MapFrames.TurkeyFocusPadding, out var centre, out var size);
                    foreach (var zoom in new[] { 1f, 0.55f })
                    {
                        camera.orthographicSize = size * zoom;
                        camera.transform.position = new Vector3(centre.x, centre.y, MapCameraRig.CameraZ);
                        markers.PosedSafeArea = new Rect(0f, 0f, screen.x, screen.y);
                        markers.ApplyViewport(screen.x, screen.y, true);
                        var count = markers.CopyLabelRects(screen.x, screen.y, labels);
                        Assert.Greater(count, 0, label + " city names are placed");

                        var shown = 0;
                        for (var step = 0; step <= 20; step++)
                        {
                            _layer.Sync(MapRoadDeliverySnapshot.Unconfigured());
                            _now = Start.AddMinutes(3 * step);
                            _layer.Sync(MapRoadDeliverySnapshot.Fixture(MapRoadDeliveryStatus.Ready, items));
                            _layer.Tick(MapRouteLayer.DrawSeconds * 2f);
                            _layer.Place(centre, camera.orthographicSize, screen.x, screen.y, labels, count);
                            var units = MapMarkerLod.UnitsPerPixel(camera.orthographicSize, screen.y);
                            var metre = MapRouteLayer.TruckPoints / MapTruckSheet.Length * MapCommandLayout.PointScale(screen.x, screen.y);
                            for (var s = 0; s < MapRouteLayer.MaxRoutes; s++)
                            {
                                if (_layer.SlotKey(s).Length == 0 || _layer.SlotYielded(s))
                                    continue;
                                shown++;
                                var p = _layer.SlotVehicle(s).transform.localPosition;
                                var at = MapMarkerLod.ToScreen(new Vector2(p.x, p.y), centre, units, screen.x, screen.y);
                                for (var l = 0; l < count * MapRouteLayer.TruckParts; l++)
                                    Assert.IsFalse(Overlaps(at + MapRouteLayer.TruckPart(_layer.SlotDirection(s), metre, l % MapRouteLayer.TruckParts), MapRouteLayer.TruckPartHalf * metre, labels[l / MapRouteLayer.TruckParts]), label + " truck " + _layer.SlotKey(s) + " at step " + step + " covers a city name " + labels[l / MapRouteLayer.TruckParts]);
                            }
                        }

                        Assert.Greater(shown, 20, label + " trucks stay visible away from city names");
                    }
                }
            }
            finally
            {
                MapDispatchDemo.End();
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void Tick_AndPlace_DoNotAllocate()
        {
            var items = new[]
            {
                Timed("dl_a", "ankara", "istanbul", Start, Start.AddMinutes(40)),
                Timed("dl_b", "izmir", "antalya", Start, Start.AddMinutes(40))
            };
            _layer.Sync(MapRoadDeliverySnapshot.Fixture(MapRoadDeliveryStatus.Ready, items));
            var labels = new[] { new Rect(0f, 0f, 40f, 20f), new Rect(900f, 500f, 80f, 30f) };
            _layer.Tick(0.1f);
            _layer.Place(Vector2.zero, 12f, 1920f, 1080f, labels, 2);
            Assert.That(() => _layer.Tick(1f / 60f), Is.Not.AllocatingGCMemory(), "drawing in");
            _layer.Tick(MapRouteLayer.DrawSeconds * 2f);
            Assert.That(() => _layer.Tick(1f / 60f), Is.Not.AllocatingGCMemory(), "travelling");
            Assert.That(() => _layer.Place(Vector2.zero, 12f, 1920f, 1080f, labels, 2), Is.Not.AllocatingGCMemory(), "placing");
            _layer.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.Low);
            Assert.That(() => _layer.Tick(MapRouteLayer.LowStepSeconds), Is.Not.AllocatingGCMemory(), "a Low step");
        }

        static void Depart(string job)
        {
            Assert.IsTrue(MapDispatch.Jobs.TryGet(job, out var offer));
            Assert.IsTrue(MapDispatch.ChooseRoute(job, offer.RouteOptions[0].RouteId));
            Assert.IsTrue(MapDispatch.TryAccept(job));
            Assert.IsTrue(MapDispatch.Jobs.TryGet(job, out var accepted));
            MapJobsEquipmentSelection.Sync(accepted, MapDispatch.Jobs, MapDispatch.Fleet);
            Assert.IsTrue(MapDispatch.TryStart(job));
        }

        Vector2[] Points(int slot)
        {
            var count = _layer.SlotPointCount(slot);
            var points = new Vector2[count];
            for (var i = 0; i < count; i++)
                points[i] = _layer.SlotPoint(slot, i);
            return points;
        }

        float[] Cumulative(int slot)
        {
            var points = Points(slot);
            var cumulative = new float[points.Length];
            MapRouteMesh.Measure(points, cumulative, points.Length);
            return cumulative;
        }

        static bool Overlaps(Vector2 centre, Vector2 half, Rect rect)
        {
            return centre.x + half.x > rect.xMin && centre.x - half.x < rect.xMax && centre.y + half.y > rect.yMin && centre.y - half.y < rect.yMax;
        }
    }

    /// <summary>fb8 2: the pure maths behind the map truck (no scene objects): its schedule, its stretches and its drawn headings.</summary>
    public sealed class MapTruckMathTests
    {
        static readonly DateTime Start = new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);

        [Test]
        public void ScheduleShare_FollowsStartAndArrivalOrTheNodeTimes()
        {
            var start = Start.Ticks;
            var arrival = Start.AddMinutes(40).Ticks;
            Assert.AreEqual(0f, MapRouteLayer.ScheduleShare(Start.AddMinutes(-5).Ticks, start, arrival, null, null, 0), "before the start: at the origin");
            Assert.AreEqual(0.25f, MapRouteLayer.ScheduleShare(Start.AddMinutes(10).Ticks, start, arrival, null, null, 0), 1e-4f);
            Assert.AreEqual(0.5f, MapRouteLayer.ScheduleShare(Start.AddMinutes(20).Ticks, start, arrival, null, null, 0), 1e-4f);
            Assert.AreEqual(1f, MapRouteLayer.ScheduleShare(Start.AddMinutes(50).Ticks, start, arrival, null, null, 0), "past the arrival: at the destination");

            // Three nodes: the first leg is a third of the road but takes 30 of the 40 minutes (a slow corridor).
            var nodeTicks = new[] { start, Start.AddMinutes(30).Ticks, arrival };
            var nodeShare = new[] { 0f, 1f / 3f, 1f };
            Assert.AreEqual(1f / 6f, MapRouteLayer.ScheduleShare(Start.AddMinutes(15).Ticks, start, arrival, nodeTicks, nodeShare, 3), 1e-4f);
            Assert.AreEqual(1f / 3f, MapRouteLayer.ScheduleShare(Start.AddMinutes(30).Ticks, start, arrival, nodeTicks, nodeShare, 3), 1e-4f);
            Assert.AreEqual(2f / 3f, MapRouteLayer.ScheduleShare(Start.AddMinutes(35).Ticks, start, arrival, nodeTicks, nodeShare, 3), 1e-4f);
            Assert.AreEqual(1f, MapRouteLayer.ScheduleShare(Start.AddMinutes(41).Ticks, start, arrival, nodeTicks, nodeShare, 3));
        }

        [Test]
        public void TruckParts_CoverTheTruckFromNoseToTail()
        {
            var nose = MapRouteLayer.TruckPart(Vector2.right, 1f, 0);
            var tail = MapRouteLayer.TruckPart(Vector2.right, 1f, MapRouteLayer.TruckParts - 1);
            Assert.AreEqual(-MapTruckSheet.Coupling, nose.x + MapRouteLayer.TruckPartHalf.x, 1e-4f, "up to the bumper");
            Assert.AreEqual(-MapTruckSheet.Coupling - MapTruckSheet.Length, tail.x - MapRouteLayer.TruckPartHalf.x, 1e-4f, "back to the trailer's doors");
            Assert.Less(nose.x - tail.x, (MapRouteLayer.TruckParts - 1) * MapRouteLayer.TruckPartHalf.x * 2f, "no gap between two stretches");
            Assert.Less(MapRouteLayer.TruckPart(Vector2.up, 1f, MapRouteLayer.TruckParts - 1).y, 0f, "heading north the trailer is below it");
        }

        [Test]
        public void Heading_GoesRoundClockwiseFromNorthAndLiesAlongTheRoad()
        {
            Assert.AreEqual(0, MapTruckSheet.Heading(Vector2.up));
            Assert.AreEqual(MapTruckSheet.Headings / 4, MapTruckSheet.Heading(Vector2.right));
            Assert.AreEqual(MapTruckSheet.Headings / 2, MapTruckSheet.Heading(Vector2.down));
            Assert.AreEqual(MapTruckSheet.Headings * 3 / 4, MapTruckSheet.Heading(Vector2.left));
            // The drawn truck's side runs along the road on the map in every direction (half a step of the drawings at most).
            for (var degrees = 0; degrees < 360; degrees += 5)
            {
                var road = new Vector2(Mathf.Sin(degrees * Mathf.Deg2Rad), Mathf.Cos(degrees * Mathf.Deg2Rad));
                var a = MapTruckSheet.Radians(MapTruckSheet.Heading(road));
                var drawn = new Vector2(Mathf.Sin(a), Mathf.Cos(a) * Mathf.Sin(MapTruckSheet.Pitch * Mathf.Deg2Rad));
                Assert.Less(Vector2.Angle(road, drawn), 5f, degrees + " degrees");
            }
        }

        [Test]
        public void Sheet_HasEveryHeadingInItsOwnCell()
        {
            var seen = new System.Collections.Generic.List<RectInt>();
            for (var h = 0; h < MapTruckSheet.Headings; h++)
            {
                foreach (var cell in new[] { MapTruckSheet.CabRect(h), MapTruckSheet.TrailerRect(h, false), MapTruckSheet.TrailerRect(h, true) })
                {
                    Assert.IsTrue(cell.xMin >= 0 && cell.yMin >= 0 && cell.xMax <= MapTruckSheet.Width && cell.yMax <= MapTruckSheet.Height, cell + " is on the sheet");
                    foreach (var other in seen)
                        Assert.IsFalse(cell.Overlaps(other), cell + " / " + other);
                    seen.Add(cell);
                }
            }
        }

        [Test]
        public void AssembleRoute_MarksWhereEachNodeLiesOnTheLine()
        {
            MapDispatchDemo.Begin();
            try
            {
                var jobs = MapDispatchDemo.Jobs;
                for (var j = 0; j < jobs.Items.Length; j++)
                {
                    var options = jobs.Items[j].RouteOptions;
                    for (var o = 0; o < options.Length; o++)
                    {
                        var route = options[o].Route;
                        var id = options[o].RouteId;
                        var points = new Vector2[MapRoadNetwork.MaxRoutePoints];
                        var plain = new Vector2[MapRoadNetwork.MaxRoutePoints];
                        var marks = new int[route.NodeIds.Length];
                        var count = MapRoadNetwork.AssembleWorldRoute(route.NodeIds, route.EdgeIds, points, marks);
                        Assert.AreEqual(MapRoadNetwork.AssembleWorldRoute(route.NodeIds, route.EdgeIds, plain), count, id + ": the same line");
                        Assert.Greater(count, 1, id);
                        Assert.AreEqual(0, marks[0], id + ": the first node is the line's start");
                        Assert.AreEqual(count - 1, marks[marks.Length - 1], id + ": the last node is its end");
                        for (var k = 1; k < marks.Length; k++)
                            Assert.Greater(marks[k], marks[k - 1], id + " node " + k + " lies further along");
                    }
                }
            }
            finally
            {
                MapDispatchDemo.End();
            }
        }
    }
}
