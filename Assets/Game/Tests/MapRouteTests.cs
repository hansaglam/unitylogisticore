using LogistiCore.Facility;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// 13 Dec map routes: the transport styles of every mode, the line mesh built once and drawn in through the
    /// shader's fill, the vehicle riding it, the road store sync, Effects quality Low and no allocation per frame.
    /// </summary>
    public sealed class MapRouteTests
    {
        GameObject _cameraObject;
        GameObject _layerObject;
        MapRouteLayer _layer;
        Camera _camera;

        [SetUp]
        public void SetUp()
        {
            _cameraObject = new GameObject("RouteTestCamera", typeof(Camera));
            _cameraObject.hideFlags = HideFlags.DontSave;
            _camera = _cameraObject.GetComponent<Camera>();
            _camera.orthographic = true;
            _camera.orthographicSize = 12f;
            _layerObject = new GameObject(MapRouteLayer.ObjectName);
            _layerObject.hideFlags = HideFlags.DontSave;
            _layer = MapRouteLayer.Create(_layerObject, _camera);
            _layer.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.High);
        }

        [TearDown]
        public void TearDown()
        {
            if (_layerObject != null)
                Object.DestroyImmediate(_layerObject);
            if (_cameraObject != null)
                Object.DestroyImmediate(_cameraObject);
            MapRoadDeliveryStore.ClearOverride();
        }

        [Test]
        public void Styles_FollowThePlanForEveryMode()
        {
            var road = MapTransportStyles.Get(MapTransportMode.Road);
            Assert.AreEqual(MapRoutePattern.Solid, road.Pattern, "road: solid");
            Assert.Greater(road.Color.r, 0.9f, "road: orange");
            Assert.That(road.Color.g, Is.InRange(0.4f, 0.7f));
            Assert.Less(road.Color.b, 0.3f);
            Assert.AreEqual(0f, road.Arc, "road: straight");

            var rail = MapTransportStyles.Get(MapTransportMode.Rail);
            Assert.AreEqual(MapRoutePattern.Ties, rail.Pattern, "rail: cross ties");
            Assert.Greater(rail.Color.b, rail.Color.g, "rail: purple");
            Assert.Greater(rail.Color.r, rail.Color.g);
            Assert.Greater(rail.PeriodPixels, 0f);
            Assert.That(rail.Duty, Is.InRange(0.1f, 0.6f));

            var sea = MapTransportStyles.Get(MapTransportMode.Sea);
            Assert.AreEqual(MapRoutePattern.Dashed, sea.Pattern, "sea: dashed");
            Assert.Greater(sea.Color.b, 0.9f, "sea: light blue");
            Assert.Greater(sea.Color.g, sea.Color.r);
            Assert.Greater(sea.PeriodPixels, 0f);

            var air = MapTransportStyles.Get(MapTransportMode.Air);
            Assert.AreEqual(MapRoutePattern.Dotted, air.Pattern, "air: dotted");
            Assert.Greater(air.Color.r, 0.9f, "air: pink");
            Assert.Greater(air.Color.b, air.Color.g);
            Assert.Greater(air.Arc, 0.1f, "air: an arc");
            Assert.IsTrue(air.IconTurns);

            var colors = new Color[MapTransportStyles.Modes.Length];
            for (var i = 0; i < MapTransportStyles.Modes.Length; i++)
            {
                var mode = MapTransportStyles.Modes[i];
                var style = MapTransportStyles.Get(mode);
                Assert.AreEqual(mode, style.Mode);
                Assert.Greater(style.WidthPixels, 3f, mode + " is readable");
                Assert.IsNotNull(UiIcons.Get(style.Icon), mode + " has a Material Symbols vehicle icon");
                colors[i] = style.Color;
                for (var j = 0; j < i; j++)
                    Assert.AreNotEqual(colors[j], colors[i], "each mode has its own colour");
            }

            Assert.IsTrue(MapTransportStyles.OpenInThisVersion(MapTransportMode.Road));
            Assert.IsFalse(MapTransportStyles.OpenInThisVersion(MapTransportMode.Rail), "v2.0 is road only");
            Assert.IsFalse(MapTransportStyles.OpenInThisVersion(MapTransportMode.Sea));
            Assert.IsFalse(MapTransportStyles.OpenInThisVersion(MapTransportMode.Air));
        }

        [Test]
        public void Materials_RenderEveryModeWithTheRouteShader()
        {
            var template = Resources.Load<Material>(MapRouteLayer.MaterialResource);
            Assert.IsNotNull(template, "the route material is in Resources, so the shader ships in builds");
            Assert.AreEqual(MapRouteLayer.ShaderName, template.shader.name);
            Assert.IsTrue(template.shader.isSupported, "the route shader compiles for this editor's graphics API");
            for (var i = 0; i < MapTransportStyles.Modes.Length; i++)
            {
                var mode = MapTransportStyles.Modes[i];
                var style = MapTransportStyles.Get(mode);
                var material = _layer.MaterialFor(mode);
                Assert.IsNotNull(material, mode.ToString());
                Assert.AreEqual(MapRouteLayer.ShaderName, material.shader.name);
                Assert.Greater(material.passCount, 0);
                Assert.AreEqual((float)style.Pattern, material.GetFloat("_Pattern"), mode.ToString());
                Assert.AreEqual(style.WidthPixels, material.GetFloat("_WidthPixels"), 1e-4f);
                Assert.AreEqual(style.PeriodPixels, material.GetFloat("_PeriodPixels"), 1e-4f);
                Assert.AreEqual(style.Duty, material.GetFloat("_Duty"), 1e-4f);
                var color = material.GetColor("_Color");
                Assert.AreEqual(style.Color.r, color.r, 0.01f, mode.ToString());
                Assert.AreEqual(style.Color.g, color.g, 0.01f);
                Assert.AreEqual(style.Color.b, color.b, 0.01f);
                Assert.AreSame(material, _layer.MaterialFor(mode), "one shared material per mode");

                var slot = _layer.Show("mode-" + mode, mode, new Vector2(0f, 0f), new Vector2(10f, 3f));
                Assert.GreaterOrEqual(slot, 0);
                Assert.AreSame(material, _layer.SlotMaterial(slot));
                Assert.AreEqual(mode, _layer.SlotMode(slot));
            }

            Assert.AreEqual(4, _layer.RouteCount);
        }

        [Test]
        public void Mesh_StraightForRoadAndAnArcForAirWithShareAlongTheLine()
        {
            var origin = new Vector2(-5f, 2f);
            var destination = new Vector2(7f, 6f);
            var road = _layer.Show("road", MapTransportMode.Road, origin, destination);
            var mesh = _layer.SlotMesh(road);
            Assert.AreEqual(MapRouteMesh.StraightPoints * 2, mesh.vertexCount);
            Assert.AreEqual((MapRouteMesh.StraightPoints - 1) * 6, mesh.triangles.Length);
            var uv2 = new System.Collections.Generic.List<Vector2>();
            mesh.GetUVs(2, uv2);
            Assert.AreEqual(0f, uv2[0].x, 1e-5f, "share 0 at the origin");
            Assert.AreEqual(1f, uv2[uv2.Count - 1].x, 1e-5f, "share 1 at the destination");
            var uv0 = new System.Collections.Generic.List<Vector2>();
            mesh.GetUVs(0, uv0);
            Assert.AreEqual(-1f, uv0[0].y);
            Assert.AreEqual(1f, uv0[1].y);
            Assert.AreEqual(Vector2.Distance(origin, destination), uv0[uv0.Count - 1].x, 1e-3f, "distance in world units");
            Assert.IsTrue(mesh.bounds.Contains(new Vector3(origin.x, origin.y, 0f)));
            Assert.IsTrue(mesh.bounds.Contains(new Vector3(destination.x, destination.y, 0f)));

            var air = _layer.Show("air", MapTransportMode.Air, origin, destination);
            Assert.AreEqual(MapRouteMesh.CurvedPoints, _layer.SlotPointCount(air));
            Assert.AreEqual(origin, _layer.SlotPoint(air, 0));
            Assert.AreEqual(destination, _layer.SlotPoint(air, MapRouteMesh.CurvedPoints - 1));
            var middle = _layer.SlotPoint(air, MapRouteMesh.CurvedPoints / 2);
            var along = destination - origin;
            var left = new Vector2(-along.y, along.x).normalized;
            var offset = Vector2.Dot(middle - (origin + destination) * 0.5f, left);
            Assert.Greater(offset, along.magnitude * 0.1f, "the air route bows to the left of travel");
        }

        [Test]
        public void Draw_FillsFromOriginToDestinationAndTheVehicleRidesTheHead()
        {
            var origin = new Vector2(0f, 0f);
            var destination = new Vector2(10f, 0f);
            var slot = _layer.Show("d1", MapTransportMode.Road, origin, destination);
            var mesh = _layer.SlotMesh(slot);
            Assert.AreEqual(0f, _layer.SlotFill(slot), "starts empty");
            Assert.AreEqual(0f, _layer.SlotShaderFill(slot), 1e-4f);

            _layer.Tick(MapRouteLayer.DrawSeconds * 0.5f);
            Assert.AreEqual(0.5f, _layer.SlotFill(slot), 1e-3f);
            var shaderFill = _layer.SlotShaderFill(slot);
            Assert.That(shaderFill, Is.InRange(0.3f, 0.7f), "half drawn");
            var vehicle = _layer.SlotVehicle(slot).transform.localPosition;
            Assert.AreEqual(shaderFill * 10f, vehicle.x, 1e-3f, "the vehicle rides the drawing head");
            Assert.IsTrue(_layer.SlotVehicle(slot).gameObject.activeSelf);

            _layer.Tick(MapRouteLayer.DrawSeconds);
            Assert.AreEqual(1f, _layer.SlotFill(slot));
            Assert.AreEqual(MapRouteLayer.FullFill, _layer.SlotShaderFill(slot), 1e-4f, "the whole line shows");
            Assert.AreSame(mesh, _layer.SlotMesh(slot), "the mesh is built once");
            Assert.AreEqual(4, mesh.vertexCount);

            var before = _layer.SlotVehicle(slot).transform.localPosition.x;
            _layer.Tick(MapRouteLayer.TravelSeconds * 0.25f);
            var after = _layer.SlotVehicle(slot).transform.localPosition.x;
            Assert.AreNotEqual(before, after, "the vehicle travels along the line");
            Assert.That(after, Is.InRange(0f, 10f));
            Assert.AreEqual(MapTruckSheet.Headings / 4, _layer.SlotCabHeading(slot), "faces the way it goes");

            var back = _layer.Show("d2", MapTransportMode.Road, destination, origin);
            _layer.Tick(0.3f);
            Assert.AreEqual(MapTruckSheet.Headings * 3 / 4, _layer.SlotCabHeading(back), "a westward truck faces west");
        }

        [Test]
        public void Vehicle_KeepsAConstantScreenSize()
        {
            var slot = _layer.Show("size", MapTransportMode.Road, Vector2.zero, new Vector2(8f, 0f));
            _layer.Tick(0.1f);
            var near = _layer.SlotVehicle(slot).transform.localScale.x;
            _camera.orthographicSize = 24f;
            _layer.Tick(0.1f);
            var far = _layer.SlotVehicle(slot).transform.localScale.x;
            Assert.AreEqual(near * 2f, far, near * 0.01f, "twice the world size when the camera sees twice as much");
            Assert.Greater(_layer.SlotVehicle(slot).sortingOrder, MapRouteLayer.LineOrder);
        }

        [Test]
        public void Low_DrawsAtOnceAndParksTheVehicleHalfWay()
        {
            _layer.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.Low);
            var slot = _layer.Show("low", MapTransportMode.Road, new Vector2(0f, 0f), new Vector2(10f, 4f));
            Assert.AreEqual(1f, _layer.SlotFill(slot), "no draw-in");
            Assert.AreEqual(MapRouteLayer.FullFill, _layer.SlotShaderFill(slot), 1e-4f);
            for (var i = 0; i < 30; i++)
                _layer.Tick(0.5f);
            var position = _layer.SlotVehicle(slot).transform.localPosition;
            Assert.AreEqual(5f, position.x, 1e-3f, "parked half way");
            Assert.AreEqual(2f, position.y, 1e-3f);
        }

        [Test]
        public void Sync_DrawsActiveRoadDeliveriesOnceAndDropsFinishedOnes()
        {
            var items = new[]
            {
                new MapRoadDeliveryItem("dl_1", "c1", MapRoadLifecycle.Active, "ankara", "istanbul", "t1", "", false),
                new MapRoadDeliveryItem("dl_2", "c2", MapRoadLifecycle.Active, "izmir", "antalya", "t2", "", true),
                new MapRoadDeliveryItem("dl_3", "c3", MapRoadLifecycle.Active, "ankara", "nowhere", "t3", "", false),
                new MapRoadDeliveryItem("dl_4", "c4", MapRoadLifecycle.Active, "bursa", "bursa", "t4", "", false)
            };
            _layer.Sync(MapRoadDeliverySnapshot.Fixture(MapRoadDeliveryStatus.Ready, items));
            Assert.AreEqual(2, _layer.RouteCount, "only routes between two known, different cities");
            Assert.AreEqual(MapTransportMode.Road, _layer.SlotMode(0), "deliveries carry no mode yet: road");

            _layer.Tick(MapRouteLayer.DrawSeconds * 2f);
            var firstKey = _layer.SlotKey(0);
            _layer.Sync(MapRoadDeliverySnapshot.Fixture(MapRoadDeliveryStatus.Ready, items));
            Assert.AreEqual(2, _layer.RouteCount);
            Assert.AreEqual(firstKey, _layer.SlotKey(0));
            Assert.AreEqual(1f, _layer.SlotFill(0), "a delivery seen before is not drawn again");

            // dl_2 can be collected: its truck waits at the destination.
            var arrived = _layer.SlotKey(0) == "dl_2" ? 0 : 1;
            var destination = MapProjection.Project(36.891928, 30.698030);
            var parked = _layer.SlotVehicle(arrived).transform.localPosition;
            Assert.AreEqual(destination.x, parked.x, 1e-3f);
            Assert.AreEqual(destination.y, parked.y, 1e-3f);

            _layer.Sync(MapRoadDeliverySnapshot.Fixture(MapRoadDeliveryStatus.Ready, new[] { items[0] }));
            Assert.AreEqual(1, _layer.RouteCount, "a finished delivery's line goes");
            _layer.Sync(MapRoadDeliverySnapshot.Unconfigured());
            Assert.AreEqual(0, _layer.RouteCount, "signed out: no lines");
        }

        [Test]
        public void Demo_ShowsEveryModeAndClearsBackToTheStore()
        {
            _layer.ShowDemo();
            Assert.IsTrue(_layer.ShowingDemo);
            Assert.AreEqual(4, _layer.RouteCount);
            var seen = new bool[4];
            for (var i = 0; i < MapRouteLayer.MaxRoutes; i++)
            {
                if (_layer.SlotKey(i).Length > 0)
                    seen[(int)_layer.SlotMode(i)] = true;
            }

            CollectionAssert.AreEqual(new[] { true, true, true, true }, seen);
            _layer.Sync(MapRoadDeliverySnapshot.Unconfigured());
            Assert.AreEqual(4, _layer.RouteCount, "the store does not clear the demo");
            _layer.ClearDemo();
            Assert.IsFalse(_layer.ShowingDemo);
        }

        [Test]
        public void Tick_DoesNotAllocate()
        {
            _layer.ShowDemo();
            _layer.Tick(0.1f);
            Assert.That(() => _layer.Tick(1f / 60f), Is.Not.AllocatingGCMemory(), "drawing in");
            _layer.Tick(MapRouteLayer.DrawSeconds * 2f);
            Assert.That(() => _layer.Tick(1f / 60f), Is.Not.AllocatingGCMemory(), "travelling");
        }

        [Test]
        public void Pool_RefusesRoutesBeyondItsSizeAndDegenerateOnes()
        {
            for (var i = 0; i < MapRouteLayer.MaxRoutes; i++)
                Assert.GreaterOrEqual(_layer.Show("r" + i, MapTransportMode.Road, Vector2.zero, new Vector2(1f + i, 1f)), 0);
            Assert.AreEqual(-1, _layer.Show("extra", MapTransportMode.Road, Vector2.zero, Vector2.one), "fixed pool");
            _layer.Sync(MapRoadDeliverySnapshot.Unconfigured());
            Assert.AreEqual(-1, _layer.Show("dot", MapTransportMode.Road, Vector2.one, Vector2.one), "no line without length");
        }
    }
}
