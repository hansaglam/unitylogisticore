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
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// İ4 views: the job card's route options (2 and 3), the depart and reroute states, the road event icons on
    /// their corridors, the route preview lines (Effects quality, no per-frame allocation), and the job card and
    /// city panel laid out at three landscape resolutions.
    /// </summary>
    public sealed class MapRouteChoiceViewTests
    {
        static readonly Vector2[] Screens =
        {
            new Vector2(2532f, 1170f),
            new Vector2(1920f, 1080f),
            new Vector2(844f, 390f)
        };

        static readonly Rect[] Safes =
        {
            new Rect(141f, 63f, 2250f, 1107f),
            new Rect(0f, 0f, 1920f, 1080f),
            new Rect(47f, 21f, 750f, 369f)
        };

        static readonly DateTime Start = new DateTime(2026, 12, 12, 9, 0, 0, DateTimeKind.Utc);
        GameObject _root;
        DateTime _now;
        Func<string, string> _resolve;

        [SetUp]
        public void SetUp()
        {
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            _resolve = MapDispatchCard.Resolve;
            MapDispatchCard.Resolve = key => key;
            _now = Start;
            MapDispatchDemo.UseClockForTests(() => _now);
            ClientServerClock.DeviceUtc = () => _now;
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            MapDispatch.ResetForTests();
            MapDispatchDemo.UseClockForTests(null);
            ClientServerClock.ResetForTests();
            MapDispatchCard.Resolve = _resolve;
            MapJobsEquipmentSelection.Clear();
            MapRoutePreview.Clear();
            MapRoadEventsStore.ClearDemo();
            AppNavigation.BlockSceneLoad = false;
            AppNavigation.SceneAvailableOverride = null;
            AppNavigation.ClearMapRequest();
        }

        MapDispatchCard Card()
        {
            _root = new GameObject("RouteCardRoot", typeof(RectTransform), typeof(Canvas));
            ((RectTransform)_root.transform).sizeDelta = new Vector2(640f, 900f);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return MapDispatchCard.Create(_root.transform, font, null);
        }

        static MapJobsItem Job(string id)
        {
            Assert.IsTrue(MapDispatch.Jobs.TryGet(id, out var item), id);
            return item;
        }

        [Test]
        public void Card_ShowsThreeOptionsShortestPreselectedWithTheirKindLabelsAndTheBackendNumbers()
        {
            // Keys stand for their lines; the event line's format joins them ("Bolu Dağı · Kar · +1sa 30dk").
            MapDispatchCard.Resolve = key => key == OpsContent.RoadEventChip ? "{0} · +{1}" : key;
            MapDispatchDemo.Begin();
            var card = Card();
            card.Present(Job(MapDispatchDemo.JobYalova), MapDispatch.Road, true);
            Assert.IsTrue(card.Visible);
            Assert.AreEqual(3, card.OptionCount);
            Assert.AreEqual(MapDispatchCopy.SelectedOptionColor, card.OptionColor(0), "the shortest is preselected: cyan (owner, 21 Dec)");
            Assert.IsTrue(card.OptionSelected(0));
            for (var i = 1; i < 3; i++)
                Assert.AreEqual(MapDispatchCopy.OtherRouteColor, card.OptionColor(i), "the others grey");
            StringAssert.StartsWith(OpsContent.RouteKindShortest, card.OptionTitle(0));
            StringAssert.StartsWith(OpsContent.RouteKindFastest, card.OptionTitle(1));
            StringAssert.StartsWith(OpsContent.RouteKindNoMotorway, card.OptionTitle(2));
            StringAssert.Contains(OpsContent.RouteToll, card.OptionFacts(0), "the toll line comes from the option's settlement");
            StringAssert.Contains(OpsContent.RouteNet, card.OptionFacts(0));
            // Owner, 21 Dec (Görev 8, A.2): the badge names the event with its icon, not its name.
            Assert.AreEqual(MapDispatchCopy.EventPicture(MapRoadEventType.Snow), card.OptionEventIconSprite(0), "the snow on Bolu is on the shortest option");
            StringAssert.Contains(MapContent.PlaceBoluDagi, card.OptionEvents(0), "with its place");
            Assert.AreEqual("", card.OptionEvents(2));
            Assert.IsTrue(card.DemoMarkVisible);
            Assert.IsFalse(card.DepartVisible, "an offer is accepted with the panel's accept button");
            Assert.IsTrue(card.StepCurrent(0));
            Assert.AreEqual(3, MapRoutePreview.Count, "the options go to the map");
            Assert.AreEqual(0, MapRoutePreview.Picked, "the map draws the shortest orange from the start");
            Assert.AreEqual(MapDispatchCopy.SelectedRouteColor, MapRoutePreview.ColorOf(0));
            Assert.AreEqual(MapDispatchCopy.OtherRouteColor, MapRoutePreview.ColorOf(1));
        }

        [Test]
        public void Card_ShowsTwoOptionsAndHighlightsThePickedOne()
        {
            MapDispatchDemo.Begin();
            var card = Card();
            card.Present(Job(MapDispatchDemo.JobKayseri), MapDispatch.Road, true);
            Assert.AreEqual(2, card.OptionCount);
            Assert.AreEqual("", card.OptionTitle(2));
            Assert.IsTrue(card.TapOption(1));
            card.Present(Job(MapDispatchDemo.JobKayseri), MapDispatch.Road, true);
            Assert.IsTrue(card.OptionSelected(1));
            Assert.IsFalse(card.OptionSelected(0));
            Assert.AreEqual(1, MapRoutePreview.Picked);
            Assert.AreEqual(MapDispatchCopy.SelectedOptionColor, card.OptionColor(1), "the picked option is cyan (owner, 21 Dec)");
            Assert.AreEqual(MapDispatchCopy.OtherRouteColor, card.OptionColor(0), "the other is grey");
            Assert.AreEqual(MapDispatchCopy.SelectedRouteColor, MapRoutePreview.ColorOf(1));
            Assert.AreEqual(MapDispatchCopy.OtherRouteColor, MapRoutePreview.ColorOf(0));
        }

        [Test]
        public void Card_DepartsAndThenShowsTheDeliveryWithItsReroutes()
        {
            MapDispatchDemo.Begin();
            var card = Card();
            MapDispatch.ChooseRoute(MapDispatchDemo.JobYalova, "rt-06-77-shortest");
            Assert.IsTrue(MapDispatch.TryAccept(MapDispatchDemo.JobYalova));
            var accepted = Job(MapDispatchDemo.JobYalova);
            MapJobsEquipmentSelection.Sync(accepted, MapDispatch.Jobs, MapDispatch.Fleet);
            card.Present(accepted, MapDispatch.Road, true);
            Assert.IsTrue(card.DepartVisible);
            Assert.IsTrue(card.DepartInteractable);
            Assert.IsTrue(card.StepCurrent(2), "route and equipment are ready");
            Assert.IsTrue(card.TapDepart());

            var running = Job(MapDispatchDemo.JobYalova);
            card.Present(running, MapDispatch.Road, true);
            Assert.AreEqual(0, card.OptionCount);
            Assert.IsFalse(card.DepartVisible);
            // Owner decision (fb3): a countdown with the Türkiye clock time ("{0} ({1})"), never a raw date.
            Assert.AreEqual(OpsContent.CountdownArrivalClock, card.ArrivalText);
            Assert.IsFalse(card.ArrivalLaterVisible);
            StringAssert.Contains(OpsContent.RouteEventSnow, card.AheadText, "the snow is ahead");
            Assert.IsTrue(card.ChangeRouteVisible);
            Assert.AreEqual(OpsContent.RouteDeparted, card.MessageText);

            _now = Start.AddSeconds(MapDispatchDemo.DelayAfterSeconds + 1d);
            MapDispatchDemo.Advance();
            card.Present(Job(MapDispatchDemo.JobYalova), MapDispatch.Road, true);
            Assert.IsTrue(card.ArrivalLaterVisible, "the arrival moved later");
            StringAssert.StartsWith(OpsContent.RouteDelay, card.DelaysText);

            Assert.IsTrue(card.TapChangeRoute());
            card.Present(Job(MapDispatchDemo.JobYalova), MapDispatch.Road, true);
            Assert.IsTrue(card.RerouteOpen);
            Assert.AreEqual(2, card.RerouteOptionCount);
            Assert.AreEqual(2, MapRoutePreview.Count, "the reroute options go to the map");
            Assert.IsTrue(card.TapReroute(1));
            card.Present(Job(MapDispatchDemo.JobYalova), MapDispatch.Road, true);
            Assert.IsFalse(card.RerouteOpen, "a done reroute closes the list");
            Assert.AreEqual(OpsContent.RouteRerouted, card.MessageText);
            StringAssert.StartsWith(OpsContent.RouteRerouteUsed, card.UsedText);
        }

        [Test]
        public void Card_HidesForAJobWithoutRouteOptions()
        {
            var card = Card();
            var item = MapJobsFixtures.Mixed().Items[0];
            card.Present(item, MapRoadDeliverySnapshot.Unconfigured(), false);
            Assert.IsFalse(card.Visible);
            Assert.AreEqual(0, MapRoutePreview.Count);
        }

        [Test]
        public void EventLayer_PutsEachEventIconOnItsCorridor()
        {
            _root = new GameObject(MapRoadEventLayer.ObjectName);
            var layer = MapRoadEventLayer.Create(_root, null);
            MapDispatchDemo.Begin();
            layer.Tick(12f, 1080f);
            Assert.AreEqual(11, layer.ShownCount, "every type is in the demo, the fog on two roads");
            for (var i = 0; i < layer.ShownCount; i++)
            {
                Assert.IsTrue(MapRoadEventsStore.Current.TryGet(layer.EventAt(i), out var roadEvent));
                Assert.IsTrue(MapRoadEventLayer.TryPlace(roadEvent.EdgeId, out var world), roadEvent.EdgeId);
                Assert.AreEqual(world.x, layer.PositionAt(i).x, 1e-4f);
                Assert.AreEqual(world.y, layer.PositionAt(i).y, 1e-4f);
                Assert.AreEqual(MapDispatchCopy.EventPicture(roadEvent.Type), layer.SpriteAt(i));
            }

            Assert.IsFalse(MapRoadEventLayer.TryPlace("e-nowhere", out _));
            MapDispatchDemo.End();
            layer.Tick(12f, 1080f);
            Assert.AreEqual(0, layer.ShownCount);
        }

        [Test]
        public void PreviewLayer_DrawsThePickedLineInAndAtOnceOnLow()
        {
            _root = new GameObject(MapRoutePreviewLayer.ObjectName);
            var layer = MapRoutePreviewLayer.Create(_root);
            layer.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.High);
            MapDispatchDemo.Begin();
            var item = Job(MapDispatchDemo.JobYalova);
            MapRoutePreview.Show(item.ContractId, item.RouteOptions, 1);
            layer.Tick(0f);
            Assert.AreEqual(3, layer.ShownCount);
            Assert.AreEqual(MapRoutePreviewLayer.PickedOrder, layer.SlotOrder(1));
            Assert.AreEqual(MapRoutePreviewLayer.OtherOrder, layer.SlotOrder(0));
            Assert.Less(layer.PickedFill, 1f, "the picked option draws in");
            layer.Tick(MapRouteLayer.DrawSeconds + 0.1f);
            Assert.AreEqual(1f, layer.PickedFill, 1e-4f);

            layer.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.Low);
            MapRoutePreview.Show(item.ContractId, item.RouteOptions, 2);
            layer.Tick(0f);
            Assert.AreEqual(1f, layer.PickedFill, 1e-4f, "Effects Low draws at once");

            MapRoutePreview.Clear();
            layer.Tick(0f);
            Assert.AreEqual(0, layer.ShownCount);
        }

        [Test]
        public void Layers_AllocateNothingPerFrame()
        {
            _root = new GameObject("RouteLayersRoot");
            var preview = MapRoutePreviewLayer.Create(new GameObject(MapRoutePreviewLayer.ObjectName));
            preview.transform.SetParent(_root.transform);
            var events = MapRoadEventLayer.Create(new GameObject(MapRoadEventLayer.ObjectName), null);
            events.transform.SetParent(_root.transform);
            preview.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.High);
            MapDispatchDemo.Begin();
            var item = Job(MapDispatchDemo.JobYalova);
            MapRoutePreview.Show(item.ContractId, item.RouteOptions, 0);
            preview.Tick(0f);
            events.Tick(12f, 1080f);
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 120; i++)
            {
                preview.Tick(1f / 60f);
                events.Tick(12f + (i % 2) * 0.5f, 1080f);
                MapDispatchDemo.Advance();
            }

            Assert.AreEqual(0L, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        [Test]
        [JobsListScreen]
        public void JobCard_RouteRowsAreTouchTargetsAtThreeResolutions()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                var label = Screens[s].x + "x" + Screens[s].y;
                MapDispatch.ResetForTests();
                MapDispatchDemo.Begin();
                if (_root != null)
                    Object.DestroyImmediate(_root);
                _root = new GameObject("JobsRouteRoot", typeof(RectTransform), typeof(Canvas));
                var scale = MapHudLayout.CanvasScale(Screens[s].x, Screens[s].y);
                var root = (RectTransform)_root.transform;
                root.sizeDelta = new Vector2(Safes[s].width / scale, Safes[s].height * 0.7f / scale);
                var view = MapJobsView.Attach(root);
                var touch = MapCommandLayout.MinTouchPixels / scale;
                view.Place(8f, 40f, 14f, 16f, touch, scale, true);
                view.Select(MapDispatchDemo.JobYalova);
                Assert.IsTrue(view.DetailVisible, label);
                var card = view.RouteCard;
                Assert.AreEqual(3, card.OptionCount, label);
                Assert.IsTrue(view.DemoToggleVisible, label);
                // Owner, 21 Dec (Görev 8): the options are side by side, one top, none over another.
                var previousRight = float.NegativeInfinity;
                var top = 0f;
                for (var i = 0; i < card.OptionCount; i++)
                {
                    var hit = MapManagementLayout.HitRect(card.OptionRect(i), scale);
                    Assert.GreaterOrEqual(hit.height, MapCommandLayout.MinTouchPixels - 0.5f, label + " option " + i);
                    var world = MapCityPanelFeedbackTests.WorldRect(card.OptionRect(i));
                    Assert.GreaterOrEqual(world.xMin, previousRight - 0.01f, label + " options are side by side and do not overlap");
                    if (i > 0)
                        Assert.AreEqual(top, world.yMax, 0.5f, label + " the options share their top");
                    top = world.yMax;
                    previousRight = world.xMax;
                }

                var toggle = MapManagementLayout.HitRect(view.DemoToggleRect, scale);
                Assert.GreaterOrEqual(toggle.height, MapCommandLayout.MinTouchPixels - 0.5f, label);
                Assert.IsTrue(card.OptionSelected(0), label + " the shortest route is preselected");
                Assert.AreEqual(0, MapRoutePreview.Picked, label);
            }
        }

        [Test]
        public void CityPanel_ShowsTheCityAndItsJobsAtThreeResolutions()
        {
            // The key-only resolver of SetUp drops the plate number: "ops.city.plate" is a "{0}" pattern (dfaa95d), so
            // the plate key keeps a placeholder here and the number must still reach the line. fb15: the pattern is a
            // short stand-in ("P{0}") and the region a short "R": since fb14 (e191fca) plate · region sit beside the
            // square image on a phone, and the raw keys, single words wider than that column, were cut to
            // "ops.city.plate 3…" at 844x390. Real copy has spaces and wraps (Fb12CityPanelAndCargoTests).
            MapDispatchCard.Resolve = key => key == OpsContent.CityPlate
                ? "P{0}"
                : key.StartsWith("ops.city.region.", System.StringComparison.Ordinal) ? "R" : key;
            MapSceneSetup.EnsureLocalization();
            var scene = EditorSceneManager.OpenScene(AppNavigation.MapScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                AppNavigation.BlockSceneLoad = true;
                AppNavigation.SceneAvailableOverride = _ => false;
                for (var s = 0; s < Screens.Length; s++)
                {
                    var label = Screens[s].x + "x" + Screens[s].y;
                    MapDispatch.ResetForTests();
                    shell.CloseContext();
                    shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                    shell.ShowCity("tr-34-istanbul");
                    var panel = shell.CityPanel;
                    Assert.IsNotNull(panel, label);
                    Assert.IsTrue(panel.gameObject.activeInHierarchy, label);
                    Assert.IsTrue(panel.IconVisible, label + " icon slot");
                    // Step 5: the plate is a badge on the header's line and shows the bare number (no "Plate {0}" copy).
                    Assert.AreEqual("34", panel.PlateLabel.text, label);
                    StringAssert.StartsWith("34", panel.PlateText, label);
                    StringAssert.DoesNotContain("…", panel.PlateText, label + " the badges are never cut");
                    Assert.AreEqual(0, panel.OfferRowCount, label);
                    Assert.IsFalse(string.IsNullOrEmpty(panel.EmptyText), label + " jobs not loaded");
                    Assert.IsTrue(panel.DemoVisible, label + " the demo is offered without a session");

                    Assert.IsTrue(panel.TapDemo(), label);
                    shell.ShowCity("tr-06-ankara");
                    Assert.AreEqual("tr-06-ankara", panel.CityId, label);
                    // Yalova, Kayseri, Antalya and the İ6 single-route Çankırı (5082f4f); İstanbul–İzmir is not listed.
                    Assert.AreEqual(4, panel.OfferRowCount, label + " only jobs leaving Ankara");
                    Assert.IsTrue(panel.DemoMarkVisible, label);
                    var scale = MapHudLayout.CanvasScale(Screens[s].x, Screens[s].y);
                    var context = MapManagementLayout.HitRect((RectTransform)panel.transform.parent, scale);
                    for (var i = 0; i < panel.OfferRowCount; i++)
                    {
                        var hit = MapManagementLayout.HitRect(panel.OfferRect(i), scale);
                        Assert.GreaterOrEqual(hit.height, MapCommandLayout.MinTouchPixels - 0.5f, label + " row " + i);
                        Assert.GreaterOrEqual(hit.xMin, context.xMin - 0.5f, label);
                        Assert.LessOrEqual(hit.xMax, context.xMax + 0.5f, label);
                    }

                    MapOneTapJobTests.SelectThenGo(shell, 0, label);
                    Assert.IsTrue(shell.ManagementOpen, label);
                    Assert.AreEqual(MapDispatchDemo.JobYalova, shell.Management.Jobs.SelectedId, label);
                    Assert.AreEqual(3, shell.Management.Jobs.RouteCard.OptionCount, label + " the job card opens on its routes");
                    shell.CloseContext();
                    MapDispatchDemo.End();
                }
            }
            finally
            {
                MapDispatchDemo.End();
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
