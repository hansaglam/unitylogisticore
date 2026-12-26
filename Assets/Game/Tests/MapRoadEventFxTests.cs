using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Görev 7 (Canlı Yollar, design §6.1/§6.3): road events on the map name their place ("Bolu Dağı · Kar") or, without
    /// a place key, their end cities ("Düzce – Bolu"); <c>clear_road</c> shows as a good surprise with the time it
    /// saves; every type has its own calm loop (<see cref="MapRoadEventFx"/>) that stays under the route lines or
    /// inside its own picture, never amber; 50 events animate without allocating; an
    /// event off the screen is not drawn; a far camera shrinks the loops and then stops them.
    /// </summary>
    public sealed class MapRoadEventFxTests
    {
        static readonly Dictionary<string, string> Lines = new Dictionary<string, string>
        {
            { OpsContent.RoadEventChip, "{0} · +{1}" },
            { OpsContent.RoadEventChipEarlier, "{0} · −{1}" },
            { OpsContent.RouteEventSnow, "Kar" },
            { OpsContent.RouteEventRoadWorks, "Yol çalışması" },
            { OpsContent.RouteEventAccident, "Kaza" },
            { OpsContent.RouteEventPassClosure, "Yol kapalı" },
            { OpsContent.RouteEventClearRoad, "Yol bomboş" },
            { OpsContent.RouteEventUnknown, "Yol olayı" },
            { MapContent.PlaceBoluDagi, "Bolu Dağı" },
            { MapContent.CityKey("tr-81-duzce"), "Düzce" },
            { MapContent.CityKey("tr-14-bolu"), "Bolu" },
            { MapContent.CityKey("tr-34-istanbul"), "İstanbul" },
            { MapContent.CityKey("tr-22-edirne"), "Edirne" },
            { OpsContent.JunctionGebze, "Gebze" }
        };

        static readonly MapRoadEventType[] Animated =
        {
            MapRoadEventType.Snow,
            MapRoadEventType.PassClosure,
            MapRoadEventType.Accident,
            MapRoadEventType.RoadWorks,
            MapRoadEventType.ClearRoad,
            MapRoadEventType.Fog,
            MapRoadEventType.Storm,
            MapRoadEventType.Flock,
            MapRoadEventType.Traffic,
            MapRoadEventType.Convoy
        };

        GameObject _root;
        Func<string, string> _resolve;

        [SetUp]
        public void SetUp()
        {
            _resolve = MapDispatchCard.Resolve;
            MapDispatchCard.Resolve = key => Lines.TryGetValue(key, out var text) ? text : "";
            LocaleService.TrySelect(LocaleCodes.Turkish);
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            MapDispatchCard.Resolve = _resolve;
            MapDispatchDemo.End();
            MapRoadEventsStore.ClearDemo();
        }

        static MapRoadEvent Event(string id, string edge, MapRoadEventType type, int minutes, string placeKey = "")
        {
            // The server's ms for new jobs (800 ms per drive minute, ROUTE_CHOICE_CONTRACT "Görev 8 eki").
            return new MapRoadEvent(id, edge, type, minutes, "", false, null, placeKey, minutes * 800L);
        }

        static void Show(params MapRoadEvent[] events)
        {
            MapRoadEventsStore.ApplyDemo(new MapRoadEventsSnapshot(MapRoadEventsStatus.Ready, events, true, true));
        }

        MapRoadEventLayer Layer(FacilityEffectsQuality quality = FacilityEffectsQuality.High)
        {
            _root = new GameObject(MapRoadEventLayer.ObjectName);
            var layer = MapRoadEventLayer.Create(_root, null);
            layer.EffectsSettings = FeelQuality.Of(quality);
            return layer;
        }

        /// <summary>The camera of the Turkey frame at 844×390, centred on <paramref name="index"/>'s event.</summary>
        static void Frame(MapRoadEventLayer layer, int index, float relative, float time)
        {
            if (layer.ShownCount == 0)
                layer.Tick(1f, 390f);
            var at = layer.PositionAt(index);
            layer.Tick(MapRoadEventFx.TurkeyFrameSize(844f / 390f) * relative, 844f, 390f, new Vector2(at.x, at.y), time);
        }

        // --- the label: place name, or the end cities ----------------------------------------------------------

        [Test]
        public void Label_NamesThePlaceWhenTheEventHasAPlaceKey()
        {
            Assert.AreEqual("Bolu Dağı", MapRoadEventChip.Place(MapContent.PlaceBoluDagi, "e-81-14"));
            var copy = MapRoadEventChip.Copy(MapRoadEventType.Snow, 72000L, MapContent.PlaceBoluDagi, "e-81-14");
            Assert.AreEqual("Bolu Dağı · Kar · +" + MapDispatchCopy.Duration(72000L, LocaleService.CurrentCulture), copy, "the DTO's extraMs, real time");
        }

        [Test]
        public void Label_FallsBackToTheEndCitiesWithoutAPlaceKey()
        {
            Assert.AreEqual("Düzce – Bolu", MapRoadEventChip.Place("", "e-81-14"));
            Assert.AreEqual("İstanbul – Gebze", MapRoadEventChip.Place("", "e-34-gebze"), "a junction end is named from the Ops table");
            Assert.AreEqual("Düzce – Bolu", MapRoadEventChip.Place("place.tr.nowhere", "e-81-14"), "a key with no name in the table");
            Assert.AreEqual("", MapRoadEventChip.Place("", "e-nowhere"), "an unknown edge has no label");
            StringAssert.StartsWith("Düzce – Bolu · Kar · +", MapRoadEventChip.Copy(MapRoadEventType.Snow, 72000L, "", "e-81-14"));
            Assert.AreEqual("Kar · +" + MapDispatchCopy.Duration(72000L, LocaleService.CurrentCulture), MapRoadEventChip.Copy(MapRoadEventType.Snow, 72000L, "", "e-nowhere"), "no label: the old copy");
            Assert.AreEqual("Düzce – Bolu · Kar", MapRoadEventChip.Copy(MapRoadEventType.Snow, ClientRouteDelay.NoExtraMs, "", "e-81-14"), "no extraMs from the server: no time");
        }

        [Test]
        public void Chip_ATapShowsThePlaceNameOfTheTappedEvent()
        {
            Show(Event("ev-1", "e-81-14", MapRoadEventType.Snow, 60, MapContent.PlaceBoluDagi));
            var layer = Layer();
            layer.Tick(12f, 1080f);
            var chipHost = new GameObject("Chip", typeof(RectTransform));
            chipHost.transform.SetParent(_root.transform, false);
            var chip = MapRoadEventChip.Create(chipHost, null);
            var at = layer.PositionAt(0);
            Assert.IsTrue(chip.Tap(layer, new Vector2(960f, 540f), new Vector2(at.x, at.y), 12f, 1920f, 1080f));
            StringAssert.StartsWith("Bolu Dağı · Kar · +", chip.CopyText);
            Assert.AreEqual(MapContent.PlaceBoluDagi, layer.PlaceKeyAt(0));
        }

        /// <summary>
        /// Owner, 21 Dec (Görev 8, decision A): the map chip writes the server's <c>events[].extraMs</c> (for new jobs)
        /// through the route duration's formatter, not drive minutes; without the field it writes no time.
        /// </summary>
        [Test]
        public void Chip_WritesTheServersExtraMsInRealTime_AndNoTimeWithoutIt()
        {
            Show(new MapRoadEvent("ev-1", "e-81-14", MapRoadEventType.Snow, 90, "", false, null, MapContent.PlaceBoluDagi, 72000L),
                new MapRoadEvent("ev-2", "e-22-34", MapRoadEventType.ClearRoad, -12, "", false, null, "", -9600L),
                new MapRoadEvent("ev-3", "e-68-50", MapRoadEventType.RoadWorks, 45, "", false));
            var layer = Layer();
            layer.Tick(12f, 1080f);
            var chipHost = new GameObject("Chip", typeof(RectTransform));
            chipHost.transform.SetParent(_root.transform, false);
            var chip = MapRoadEventChip.Create(chipHost, null);
            var culture = LocaleService.CurrentCulture;
            var copies = new List<string>();
            for (var i = 0; i < layer.ShownCount; i++)
            {
                var at = layer.PositionAt(i);
                Assert.IsTrue(chip.Tap(layer, new Vector2(960f, 540f), new Vector2(at.x, at.y), 12f, 1920f, 1080f));
                copies.Add(chip.CopyText);
            }

            CollectionAssert.Contains(copies, "Bolu Dağı · Kar · +" + MapDispatchCopy.Duration(72000L, culture), "the server's extraMs, real time");
            CollectionAssert.Contains(copies, "Edirne – İstanbul · Yol bomboş · −" + MapDispatchCopy.Duration(9600L, culture));
            CollectionAssert.Contains(copies, MapDispatchCopy.Join(MapRoadEventChip.Place("", "e-68-50"), "Yol çalışması"), "no extraMs: no time");
            foreach (var copy in copies)
                StringAssert.DoesNotContain(MapDispatchCopy.Minutes(90, culture), copy, "never the drive minutes");
        }

        [Test]
        public void Chip_ReadsLikeTheCityNamesOnAPhone()
        {
            Show(Event("ev-1", "e-81-14", MapRoadEventType.Snow, 60, MapContent.PlaceBoluDagi));
            var layer = Layer();
            layer.Tick(1f, 390f);
            var canvasHost = new GameObject("MapCanvas", typeof(RectTransform), typeof(Canvas));
            canvasHost.transform.SetParent(_root.transform, false);
            var canvas = canvasHost.GetComponent<Canvas>();
            canvas.scaleFactor = 0.3984f;
            var chipHost = new GameObject("Chip", typeof(RectTransform));
            chipHost.transform.SetParent(canvasHost.transform, false);
            var chip = MapRoadEventChip.Create(chipHost, null);
            var at = layer.PositionAt(0);
            Assert.IsTrue(chip.Tap(layer, new Vector2(422f, 195f), new Vector2(at.x, at.y), 1f, 844f, 390f));
            Assert.AreEqual(14f, chip.FontSize * canvas.scaleFactor, 0.3f, "the city names' size");
            Assert.GreaterOrEqual(chip.FontSize * canvas.scaleFactor, 12f, "at least 12 pt at 844×390");
        }

        [Test]
        public void ClearRoad_ShowsTheTimeItSavesInCyan()
        {
            var copy = MapRoadEventChip.Copy(MapRoadEventType.ClearRoad, -9600L, "", "e-22-34");
            Assert.AreEqual("Edirne – İstanbul · Yol bomboş · −" + MapDispatchCopy.Duration(9600L, LocaleService.CurrentCulture), copy);
            Assert.AreEqual(MapHudPalette.Cyan, MapDispatchCopy.EventTone(MapRoadEventType.ClearRoad));
            Assert.AreEqual(UiIcons.EventClearRoad, MapDispatchCopy.EventIcon(MapRoadEventType.ClearRoad));
            // Owner, 20 Dec: "|||" did not say what it is; the Material Symbols "speed" gauge does.
            Assert.AreEqual("speed", UiIcons.EventClearRoad);
            Assert.IsNotNull(UiIcons.Get(UiIcons.EventClearRoad), "speed.png is in the icon folder");
            Assert.AreEqual(OpsContent.RouteEventClearRoad, MapDispatchCopy.EventKey(MapRoadEventType.ClearRoad));
        }

        [Test]
        public void UnknownType_DrawsTheGenericIconWithoutALoop()
        {
            Show(Event("ev-1", "e-06-71", MapRoadEventType.Unknown, 30));
            var layer = Layer();
            Assert.DoesNotThrow(() => Frame(layer, 0, 1f, 0.5f));
            Assert.AreEqual(1, layer.ShownCount);
            Assert.AreEqual(UiIcons.Get(UiIcons.RoadEvent), layer.SpriteAt(0));
            Assert.AreEqual(MapHudPalette.Warn, layer.ColorAt(0));
            Assert.AreEqual(0, layer.Fx.ActiveParts(0), "no loop for a type the client does not know");
            Assert.AreEqual("Yol olayı · +" + MapDispatchCopy.Duration(24000L, LocaleService.CurrentCulture), MapRoadEventChip.Copy(MapRoadEventType.Unknown, 24000L, "", "e-nowhere"));
        }

        // --- the loops -----------------------------------------------------------------------------------------

        [Test]
        public void EachType_HasItsOwnMovingLoop()
        {
            var events = new MapRoadEvent[Animated.Length];
            var edges = new[] { "e-81-14", "e-37-18", "e-16-10", "e-68-50", "e-22-34", "e-57-55", "e-07-33", "e-66-58", "e-27-80", "e-63-27" };
            for (var i = 0; i < Animated.Length; i++)
                events[i] = Event("ev-" + i, edges[i], Animated[i], Animated[i] == MapRoadEventType.ClearRoad ? -12 : 40);
            Show(events);
            var layer = Layer();
            Frame(layer, 0, 1f, 0f);
            Assert.AreEqual(Animated.Length, layer.ShownCount);
            for (var i = 0; i < Animated.Length; i++)
            {
                var label = Animated[i].ToString();
                Assert.AreEqual(Animated[i], layer.TypeAt(i), label);
                Frame(layer, i, 1f, 0.25f);
                var count = layer.Fx.ActiveParts(i);
                if (Animated[i] == MapRoadEventType.Flock)
                {
                    // The flock itself hops: no part beside its picture.
                    Assert.IsTrue(layer.Fx.Sways(i, out var lift, out _));
                    Frame(layer, i, 1f, 2f);
                    Assert.IsTrue(layer.Fx.Sways(i, out var rest, out _));
                    Assert.Greater(lift, rest, "it hops, then rests");
                    continue;
                }

                Assert.Greater(count, 0, label + " has a loop");
                var before = new Vector3[count];
                var alphaBefore = new float[count];
                for (var p = 0; p < count; p++)
                {
                    before[p] = layer.Fx.PartPose(i, p);
                    alphaBefore[p] = layer.Fx.PartAlpha(i, p);
                }

                Frame(layer, i, 1f, 0.9f);
                var moved = false;
                for (var p = 0; p < count; p++)
                    moved |= (layer.Fx.PartPose(i, p) - before[p]).sqrMagnitude > 1e-8f || Mathf.Abs(layer.Fx.PartAlpha(i, p) - alphaBefore[p]) > 1e-3f;
                Assert.IsTrue(moved, label + " moves over time");

                Frame(layer, i, 1f, 0.25f + MapRoadEventFx.PeriodSeconds(Animated[i]));
                for (var p = 0; p < count; p++)
                    Assert.AreEqual(0f, (layer.Fx.PartPose(i, p) - before[p]).magnitude, 1e-3f, label + " loops back after its period");
            }
        }

        /// <summary>
        /// Owner, 26 Dec: the painted pictures move a little themselves too (the excavator trembles, the storm's cloud
        /// shakes, the car floats in the fog); a small move that closes with its loop and stops on Effects Low.
        /// </summary>
        [Test]
        public void Pictures_MoveALittle_CloseWithTheirLoop_AndRestOnEffectsLow()
        {
            var types = new[] { MapRoadEventType.RoadWorks, MapRoadEventType.Fog, MapRoadEventType.Storm };
            Show(Event("ev-0", "e-68-50", types[0], 40), Event("ev-1", "e-57-55", types[1], 40), Event("ev-2", "e-07-33", types[2], 40));
            var layer = Layer();
            for (var i = 0; i < types.Length; i++)
            {
                var period = MapRoadEventFx.PeriodSeconds(types[i]);
                var most = 0f;
                for (var f = 0; f < 64; f++)
                {
                    Frame(layer, i, 1f, period * f / 64f);
                    Assert.IsTrue(layer.Fx.Sways(i, out var lift, out var turn), types[i].ToString());
                    Assert.Less(Mathf.Abs(lift), 0.06f, types[i] + " stays on its road");
                    Assert.Less(Mathf.Abs(turn), 3f, types[i] + " never tips over");
                    most = Mathf.Max(most, Mathf.Abs(turn));
                }

                Assert.Greater(most, 0.3f, types[i] + " moves");
                Frame(layer, i, 1f, period * 0.1f);
                layer.Fx.Sways(i, out var liftBefore, out var turnBefore);
                Frame(layer, i, 1f, period * 1.1f);
                layer.Fx.Sways(i, out var liftAfter, out var turnAfter);
                Assert.AreEqual(liftBefore, liftAfter, 1e-3f, types[i] + " closes with its loop");
                Assert.AreEqual(turnBefore, turnAfter, 1e-2f, types[i] + " closes with its loop");
            }

            layer.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.Low);
            for (var i = 0; i < types.Length; i++)
            {
                Frame(layer, i, 1f, 0.3f);
                Assert.IsTrue(layer.Fx.Sways(i, out var lift, out var turn));
                Assert.AreEqual(0f, lift, types[i] + " rests on Effects Low");
                Assert.AreEqual(0f, turn, types[i] + " rests on Effects Low");
            }
        }

        [Test]
        public void Loops_AreNeverAmber_AndStayInsideTheirPictureOrUnderTheRouteLines()
        {
            var events = new MapRoadEvent[Animated.Length];
            var edges = new[] { "e-81-14", "e-37-18", "e-16-10", "e-68-50", "e-22-34", "e-57-55", "e-07-33", "e-66-58", "e-27-80", "e-63-27" };
            for (var i = 0; i < Animated.Length; i++)
                events[i] = Event("ev-" + i, edges[i], Animated[i], 40);
            Show(events);
            var layer = Layer();
            Assert.Less(MapRoadEventFx.Order, MapRouteLayer.LineOrder, "under the delivery route lines");
            Assert.Less(MapRoadEventFx.Order, MapRoutePreviewLayer.OtherOrder, "under the route options");
            Assert.Less(MapRoadEventFx.Order, MapRouteLayer.VehicleOrder, "under the trucks");
            for (var i = 0; i < Animated.Length; i++)
            {
                Frame(layer, i, 1f, 0.4f);
                Assert.AreEqual(Color.white, layer.ColorAt(i), Animated[i] + "'s picture keeps its own colours");
                for (var p = 0; p < layer.Fx.ActiveParts(i); p++)
                {
                    var tone = layer.Fx.PartColor(i, p);
                    Assert.AreEqual(MapRoadEventFx.InFront(Animated[i]) ? MapRoadEventLayer.IconOrder : MapRoadEventFx.Order, layer.Fx.PartOrder(i, p));
                    if (MapRoadEventFx.InFront(Animated[i]) && layer.Fx.PartAlpha(i, p) > 0.05f)
                    {
                        var from = (Vector2)layer.Fx.PartPose(i, p) - layer.MiddleAt(i);
                        var size = MapMarkerLod.ScaleForPixels(layer.PixelsAt(i), MapRoadEventFx.TurkeyFrameSize(844f / 390f), 390f);
                        Assert.LessOrEqual(Mathf.Max(Mathf.Abs(from.x), Mathf.Abs(from.y)), size * 0.5f, Animated[i] + " stays inside its picture");
                    }

                    Assert.IsFalse(Same(tone, MapHudPalette.Amber), Animated[i] + " never amber");
                    if (Animated[i] != MapRoadEventType.ClearRoad)
                        Assert.LessOrEqual(layer.Fx.PartReachPixels(i, p, 390f), MapRoadEventFx.MaxReachPixels + 0.5f, Animated[i] + " stays close to its icon, clear of city names");
                }
            }
        }

        static bool Same(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) < 0.02f && Mathf.Abs(a.g - b.g) < 0.02f && Mathf.Abs(a.b - b.b) < 0.02f;
        }

        [Test]
        public void FiftyEvents_AnimateWithoutAllocatingPerFrame()
        {
            var events = new MapRoadEvent[50];
            var types = Animated;
            for (var i = 0; i < events.Length; i++)
                events[i] = Event("ev-" + i, MapRoadNetwork.Edges[i * 3].Id, types[i % types.Length], 30);
            Show(events);
            var layer = Layer();
            var centre = new Vector2(layer.PositionAt(0).x, layer.PositionAt(0).y);
            var turkey = MapRoadEventFx.TurkeyFrameSize(844f / 390f);
            layer.Tick(turkey, 844f, 390f, centre, 0f);
            Assert.AreEqual(50, layer.ShownCount, "all fifty are placed");
            layer.Tick(turkey * 0.5f, 844f, 390f, centre, 0.01f);
            layer.Tick(turkey * 1.3f, 844f, 390f, centre + new Vector2(50f, 0f), 0.02f);
            layer.Tick(turkey, 844f, 390f, centre, 0.03f);

            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var f = 0; f < 240; f++)
            {
                var zoom = turkey * (0.5f + (f % 60) / 40f);
                var pan = centre + new Vector2((f % 30) * 0.4f, 0f);
                layer.Tick(zoom, 844f, 390f, pan, 0.04f + f / 60f);
            }

            Assert.AreEqual(0L, GC.GetAllocatedBytesForCurrentThread() - before, "no allocation per frame with 50 events");
        }

        // --- the place on the road ----------------------------------------------------------------------------

        /// <summary>
        /// Every event stands on its own road, never on a city: a corridor drawn with two points put it on the end city
        /// before (25 of the 152 corridors), others up to a third of their length away from the middle.
        /// </summary>
        [Test]
        public void EveryEvent_StandsOnItsRoad_HalfWayOrAtItsPass()
        {
            var points = new Vector2[MapRoadEventSpot.MaxPoints];
            var along = new float[MapRoadEventSpot.MaxPoints];
            foreach (var edge in MapRoadNetwork.Edges)
            {
                Assert.IsTrue(MapRoadEventLayer.TryPlace(edge.Id, out var at), edge.Id);
                var count = MapRoadEventSpot.Stretch(edge.Id, points, along);
                Assert.GreaterOrEqual(count, 2, edge.Id);
                var nearest = float.MaxValue;
                var share = 0f;
                for (var i = 1; i < count; i++)
                {
                    var step = points[i] - points[i - 1];
                    var t = step.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(at - points[i - 1], step) / step.sqrMagnitude) : 0f;
                    var distance = (points[i - 1] + step * t - at).magnitude;
                    if (distance >= nearest)
                        continue;
                    nearest = distance;
                    share = (along[i - 1] + step.magnitude * t) / along[count - 1];
                }

                Assert.Less(nearest, 1e-3f, edge.Id + " is on its drawn road");
                if (edge.MountainPass || edge.Id == "e-34-gebze")
                    Assert.That(share, Is.InRange(0.1f, 0.9f), edge.Id + ": the pass is away from both cities");
                else
                    Assert.AreEqual(0.5f, share, 0.01f, edge.Id + ": half way along the road");
            }
        }

        /// <summary>An event is as large in points on every phone, grows as the map comes closer, and its road is coloured.</summary>
        [Test]
        public void Picture_KeepsItsSizeInPoints_AndItsRoadIsColoured()
        {
            Show(Event("ev-1", "e-16-10", MapRoadEventType.Accident, 30), Event("ev-2", "e-06-68", MapRoadEventType.ClearRoad, -12));
            var layer = Layer();
            var turkey = MapRoadEventFx.TurkeyFrameSize(844f / 390f);
            layer.Tick(turkey, 844f, 390f, Vector2.zero, 0f);
            Assert.AreEqual(MapRoadEventLayer.IconPoints, layer.PixelsAt(0), 0.1f);
            layer.Tick(MapRoadEventFx.TurkeyFrameSize(2532f / 1170f), 2532f, 1170f, Vector2.zero, 0f);
            Assert.AreEqual(MapRoadEventLayer.IconPoints * 3f, layer.PixelsAt(0), 0.5f, "three times the pixels on a 3x phone");
            layer.Tick(turkey * MapRoadEventLayer.CloseRelative, 844f, 390f, Vector2.zero, 0f);
            Assert.AreEqual(MapRoadEventLayer.ClosePoints, layer.PixelsAt(0), 0.1f, "larger up close");
            Assert.IsTrue(layer.Stretch.VisibleAt(false, false), "the slowed road");
            Assert.IsTrue(layer.Stretch.VisibleAt(true, false), "the clear road");
            Assert.IsFalse(layer.Stretch.VisibleAt(false, true), "no event on the player's own route");
            layer.Tick(turkey * 2f, 844f, 390f, Vector2.zero, 0f);
            Assert.IsFalse(layer.Stretch.VisibleAt(false, false), "the world view hides it with the pictures");
        }

        // --- off screen and far away ---------------------------------------------------------------------------

        [Test]
        public void OffScreenEvent_IsNotDrawn()
        {
            Show(Event("ev-w", "e-22-34", MapRoadEventType.Snow, 40), Event("ev-e", "e-69-25", MapRoadEventType.Accident, 40));
            var layer = Layer();
            var turkey = MapRoadEventFx.TurkeyFrameSize(844f / 390f);
            Frame(layer, 0, 0.5f, 0.3f);
            Assert.IsTrue(layer.VisibleAt(0), "the event in view is drawn");
            Assert.Greater(layer.Fx.ActiveParts(0), 0);
            Assert.IsFalse(layer.VisibleAt(1), "Kop, far east of Edirne at a close zoom, is off the screen");
            Assert.AreEqual(0, layer.Fx.ActiveParts(1), "its loop is off too");

            Frame(layer, 1, 0.5f, 0.4f);
            Assert.IsTrue(layer.VisibleAt(1), "back on the screen");
            Assert.Greater(layer.Fx.ActiveParts(1), 0);
            Assert.IsFalse(layer.VisibleAt(0));

            layer.Tick(turkey, 844f, 390f, new Vector2(1e4f, 1e4f), 0.5f);
            Assert.IsFalse(layer.VisibleAt(0));
            Assert.IsFalse(layer.VisibleAt(1));
        }

        [Test]
        public void FarCamera_ShrinksTheLoopsAndThenStopsThem()
        {
            Show(Event("ev-1", "e-16-10", MapRoadEventType.Accident, 40));
            var layer = Layer();
            Frame(layer, 0, 1f, 0.3f);
            Assert.AreEqual(1f, layer.Fx.Level, 1e-4f, "full size over Turkey");
            Assert.IsTrue(layer.Fx.Moving);

            Frame(layer, 0, (1f + MapRoadEventFx.StopRelative) * 0.5f, 0.3f);
            Assert.That(layer.Fx.Level, Is.GreaterThan(0f).And.LessThan(1f), "smaller while zooming out");
            Assert.IsTrue(layer.Fx.Moving);

            Frame(layer, 0, MapRoadEventFx.StopRelative + 0.1f, 0.3f);
            Assert.AreEqual(0f, layer.Fx.Level, 1e-4f);
            Assert.IsFalse(layer.Fx.Moving, "stopped far away");
            Assert.AreEqual(0, layer.Fx.ActiveParts(0), "nothing left to draw");
        }

        [Test]
        public void WorldView_HidesTheIcons_AndCloserShowsThemAgain()
        {
            // Owner, 20 Dec: from the Turkey view out to the world view the icons hide too (the loops already stop);
            // zooming back in shows them again.
            Show(Event("ev-1", "e-16-10", MapRoadEventType.Accident, 40), Event("ev-2", "e-69-25", MapRoadEventType.PassClosure, 150));
            var layer = Layer();
            var aspect = 844f / 390f;
            Frame(layer, 0, 1f, 0.3f);
            Assert.IsTrue(layer.VisibleAt(0), "over Turkey");
            Assert.IsTrue(layer.VisibleAt(1), "over Turkey");

            Frame(layer, 0, (1f + MapRoadEventFx.StopRelative) * 0.5f, 0.3f);
            Assert.IsTrue(layer.VisibleAt(0), "still shown while the loops shrink");

            var at = layer.PositionAt(0);
            var world = MapFrames.MaximumOrthographicSize(aspect);
            layer.Tick(world, 844f, 390f, new Vector2(at.x, at.y), 0.4f);
            Assert.IsFalse(layer.VisibleAt(0), "the world view shows no event icon");
            Assert.IsFalse(layer.VisibleAt(1), "the world view shows no event icon");
            Assert.AreEqual(0, layer.Fx.ActiveParts(0));
            Assert.AreEqual(-1, layer.HitAt(new Vector2(422f, 195f), new Vector2(at.x, at.y), world, 844f, 390f), "a hidden icon takes no tap");

            Frame(layer, 0, MapRoadEventFx.StopRelative + 0.05f, 0.5f);
            Assert.IsFalse(layer.VisibleAt(0), "hidden from where the loops stop");

            Frame(layer, 0, 1f, 0.6f);
            Assert.IsTrue(layer.VisibleAt(0), "back over Turkey: shown again");
            Assert.IsTrue(layer.VisibleAt(1), "back over Turkey: shown again");
            Assert.Greater(layer.Fx.ActiveParts(0), 0, "and its loop plays");
        }

        // --- the demo: all five types --------------------------------------------------------------------------

        [Test]
        public void Demo_ShowsEveryType_KopAndAnkaraAksarayIncluded()
        {
            MapDispatchDemo.Begin();
            var events = MapRoadEventsStore.Current.Events;
            // The fog lies over an area: it is on two roads (road_events_v5).
            Assert.AreEqual(Animated.Length + 1, events.Length, "one of each type");
            for (var t = 0; t < Animated.Length; t++)
            {
                var found = false;
                for (var i = 0; i < events.Length; i++)
                    found |= events[i].Type == Animated[t];
                Assert.IsTrue(found, Animated[t] + " is in the demo");
            }

            Assert.IsTrue(MapRoadEventsStore.Current.TryGet(MapDispatchDemo.EventPassClosure, out var kop));
            Assert.AreEqual("e-69-25", kop.EdgeId);
            Assert.AreEqual(MapRoadEventType.PassClosure, kop.Type);
            Assert.AreEqual(MapContent.PlaceKop, kop.PlaceKey, "Kop carries its place key, as the server sends it");
            Assert.Greater(kop.ExtraMinutes, 0);

            Assert.IsTrue(MapRoadEventsStore.Current.TryGet(MapDispatchDemo.EventClearRoad, out var clear));
            Assert.AreEqual("e-06-68", clear.EdgeId, "Ankara – Aksaray");
            Assert.AreEqual(MapRoadEventType.ClearRoad, clear.Type);
            Assert.Less(clear.ExtraMinutes, 0, "a clear road saves time");
            Assert.IsFalse(clear.OnMyRoute, "no demo delivery is tied to the new events");
            Assert.IsFalse(kop.OnMyRoute);
        }

        [Test]
        public void LowEffects_KeepTheIconsStill()
        {
            Show(Event("ev-1", "e-16-10", MapRoadEventType.Accident, 40));
            var layer = Layer(FacilityEffectsQuality.Low);
            Frame(layer, 0, 1f, 0.3f);
            Assert.IsFalse(layer.Fx.Moving, "Effects Low: no loops");
            Assert.AreEqual(0, layer.Fx.ActiveParts(0));
            Assert.IsTrue(layer.VisibleAt(0));
        }

        /// <summary>
        /// After a script reload (the built flag starts over) the layer builds again: the loop parts made before it are
        /// cleared with the icons, so no still flake or light stays on the map beside the new ones.
        /// </summary>
        [Test]
        public void Rebuild_AfterAScriptReload_LeavesNoOldLoopParts()
        {
            Show(Event("ev-1", "e-16-10", MapRoadEventType.Snow, 40));
            var layer = Layer(FacilityEffectsQuality.High);
            Frame(layer, 0, 1f, 0.3f);
            var children = layer.transform.childCount;
            Assert.Greater(children, MapRoadEventLayer.MaxIcons, "the loop's parts are made");

            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(MapRoadEventLayer).GetField("_built", flags).SetValue(layer, false);
            typeof(MapRoadEventLayer).GetField("_dirty", flags).SetValue(layer, true);
            Frame(layer, 0, 1f, 0.6f);
            Assert.AreEqual(children, layer.transform.childCount, "one set of icons and loop parts");
            Assert.IsTrue(layer.Fx.Moving);
        }
    }
}
