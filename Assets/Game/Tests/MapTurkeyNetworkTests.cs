using System.Collections.Generic;
using System.IO;
using System.Text;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Facility;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// İ2 Türkiye map (ROAD_NETWORK_CONTRACT): the bake from data/geo is deterministic and matches the committed
    /// catalog; new <c>tr-NN-…</c> ids and the eight old ids both resolve (contracts, deliveries, warehouse, daily
    /// city quest); a route line is the pinned corridors joined in order, edges reversed where the route runs
    /// against them; the corridor meshes split motorways from state roads; Europe is locked; and the hot paths
    /// allocate nothing.
    /// </summary>
    public sealed class MapTurkeyNetworkTests
    {
        /// <summary>Ankara → İstanbul as the backend pins it (478 km): every corridor stored İstanbul-side first.</summary>
        static readonly string[] IstanbulNodes =
        {
            "tr-06-ankara", "tr-j-gerede", "tr-14-bolu", "tr-81-duzce", "tr-54-sakarya", "tr-41-kocaeli", "tr-j-gebze", "tr-34-istanbul"
        };

        static readonly string[] IstanbulEdges =
        {
            "e-gerede-06", "e-14-gerede", "e-81-14", "e-54-81", "e-41-54", "e-gebze-41", "e-34-gebze"
        };

        /// <summary>Ankara → Amasya (329 km, the seed delivery): every corridor stored in travel direction.</summary>
        static readonly string[] AmasyaNodes = { "tr-06-ankara", "tr-71-kirikkale", "tr-19-corum", "tr-05-amasya" };
        static readonly string[] AmasyaEdges = { "e-06-71", "e-71-19", "e-19-05" };

        static string ReadData(string relative)
        {
            return File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), relative), Encoding.UTF8);
        }

        // ---- Bake ----

        [Test]
        public void Bake_IsDeterministicAndMatchesTheCommittedCatalog()
        {
            var cities = ReadData(MapTurkeyNetworkBake.CitiesJsonPath);
            var roads = ReadData(MapTurkeyNetworkBake.RoadsJsonPath);
            var first = MapTurkeyNetworkBake.Generate(cities, roads);
            var second = MapTurkeyNetworkBake.Generate(cities, roads);
            Assert.AreEqual(first, second, "Same files, same text.");
            Assert.AreEqual(first, ReadData(MapTurkeyNetworkBake.OutputPath),
                "Assets/Game/Map/Generated/MapTurkeyCatalog.cs is out of date: run LogistiCore/Map/Bake Türkiye Network.");
            Assert.AreEqual(MapTurkeyNetworkBake.Digest(cities, roads), MapTurkeyCatalog.SourceDigest);
            Assert.AreEqual(MapTurkeyNetworkBake.Digest(cities, roads), MapTurkeyNetworkBake.Digest(cities.Replace("\n", "\r\n"), roads),
                "Line endings don't change the digest.");
            Assert.IsFalse(first.Contains("\r"), "LF only.");
            Assert.AreEqual("lc_tr_cities_v1", MapTurkeyCatalog.CityCatalogVersion);
            Assert.AreEqual("lc_tr_roads_v1", MapTurkeyCatalog.RoadNetworkVersion);
        }

        [Test]
        public void Bake_RefusesBrokenData()
        {
            var cities = ReadData(MapTurkeyNetworkBake.CitiesJsonPath);
            var roads = ReadData(MapTurkeyNetworkBake.RoadsJsonPath);
            Assert.Throws<System.FormatException>(() => MapTurkeyNetworkBake.Generate(cities.Replace("lc_tr_cities_v1", "lc_tr_cities_v9"), roads));
            Assert.Throws<System.FormatException>(() => MapTurkeyNetworkBake.Generate(cities, System.Text.RegularExpressions.Regex.Replace(roads, "\"b\": *\"tr-j-gebze\"", "\"b\": \"tr-j-nowhere\"")));
            Assert.Throws<System.FormatException>(() => MapTurkeyNetworkBake.Generate(cities, "{"));
        }

        [Test]
        public void Catalog_Has81CitiesSevenJunctionsAnd152Corridors()
        {
            Assert.AreEqual(81, MapCities.All.Length);
            Assert.AreEqual(7, MapRoadNetwork.Junctions.Length);
            Assert.AreEqual(152, MapRoadNetwork.Edges.Length);
            var motorways = 0;
            var points = 0;
            for (var i = 0; i < MapRoadNetwork.Edges.Length; i++)
            {
                var edge = MapRoadNetwork.Edges[i];
                Assert.AreEqual(points, edge.First, edge.Id);
                Assert.GreaterOrEqual(edge.Count, 2, edge.Id);
                Assert.IsTrue(MapRoadNetwork.TryNode(edge.A, out _, out _), edge.Id);
                Assert.IsTrue(MapRoadNetwork.TryNode(edge.B, out _, out _), edge.Id);
                points += edge.Count;
                if (edge.Motorway)
                    motorways++;
            }

            Assert.AreEqual(23, motorways);
            Assert.AreEqual(points * 2, MapRoadNetwork.Polyline.Length);

            var tiers = new int[5];
            for (var i = 0; i < MapCities.All.Length; i++)
                tiers[MapCities.All[i].Tier]++;
            Assert.AreEqual(new[] { 0, 6, 18, 28, 29 }, tiers);
        }

        // ---- Ids ----

        [Test]
        public void Ids_NewAndOldResolveToTheSameCity()
        {
            Assert.IsTrue(MapCities.TryGet("tr-06-ankara", out var byNew));
            Assert.IsTrue(MapCities.TryGet("ankara", out var byOld));
            Assert.AreEqual("tr-06-ankara", byOld.Id);
            Assert.AreEqual(byNew.Id, byOld.Id);
            Assert.AreEqual("06", byNew.Plate);
            Assert.AreEqual("ic_anadolu", byNew.Region);
            Assert.AreEqual(1, byNew.Tier);
            Assert.AreEqual("tr-34-istanbul", MapCities.Canonical("istanbul"));
            Assert.AreEqual("tr-46-kahramanmaras", MapCities.Canonical("tr-46-kahramanmaras"));
            Assert.AreEqual("synthetic_city", MapCities.Canonical("synthetic_city"));
            Assert.IsTrue(MapCities.Same("izmir", "tr-35-izmir"));
            Assert.IsFalse(MapCities.Same("izmir", "tr-06-ankara"));
            Assert.IsFalse(MapCities.TryGet("", out _));
            Assert.IsFalse(MapCities.TryGet(null, out _));
            Assert.IsFalse(MapCities.TryGet("tr-j-gebze", out _), "A junction is not a city.");
            Assert.AreEqual("Istanbul", MapCities.Name(MapCities.All[33], "en"));
            Assert.AreEqual("İstanbul", MapCities.Name(MapCities.All[33], "tr"));

            var legacy = new[] { "izmir", "istanbul", "ankara", "bursa", "antalya", "adana", "diyarbakir", "trabzon" };
            for (var i = 0; i < legacy.Length; i++)
            {
                Assert.IsTrue(MapCities.TryGet(legacy[i], out var city), legacy[i]);
                Assert.AreEqual(legacy[i], city.LegacyId);
                Assert.AreEqual(MapContent.CityKey(city.Id), MapContent.CityKey(legacy[i]), "One name for both ids.");
                CollectionAssert.Contains(MapContent.Keys, MapContent.CityKey(legacy[i]));
            }
        }

        [Test]
        public void Ids_EveryCityHasAMapTableKey()
        {
            for (var i = 0; i < MapCities.All.Length; i++)
                CollectionAssert.Contains(MapContent.Keys, "cities." + MapCities.All[i].Id);
            CollectionAssert.Contains(MapContent.Keys, MapContent.LockedSoon);
            Assert.AreEqual(MapContent.Keys.Length, new HashSet<string>(MapContent.Keys).Count, "No duplicate keys.");
        }

        [Test]
        public void Ids_DeliveriesContractsWarehouseAndDailyQuestShowWithNewAndOldIds()
        {
            Assert.IsTrue(ClientStoreBridge.CityKnown("tr-05-amasya"));
            Assert.IsTrue(ClientStoreBridge.CityKnown("ankara"));
            Assert.IsFalse(ClientStoreBridge.CityKnown("bg-sof-sofia"));

            var fresh = Delivery("d-new", "tr-06-ankara", "tr-05-amasya", true);
            var old = Delivery("d-old", "ankara", "istanbul", false);
            Assert.IsTrue(ClientRoadFilter.CanPresentAsRoad(fresh));
            Assert.IsTrue(ClientRoadFilter.CanPresentAsRoad(old));
            var road = ClientStoreBridge.Road(new ClientDeliveryPage(new[] { fresh, old }, ""));
            Assert.AreEqual(2, road.Items.Length);
            Assert.AreEqual(329, road.Items[0].DistanceKm);
            Assert.IsTrue(road.Items[0].Route.HasEdges);
            CollectionAssert.AreEqual(AmasyaEdges, road.Items[0].Route.EdgeIds);
            Assert.IsFalse(road.Items[1].Route.HasEdges, "Old contracts have no routing.");
            Assert.IsTrue(road.Items[1].HasOriginCity && road.Items[1].HasDestinationCity);

            var jobs = ClientStoreBridge.Jobs(new ClientContractPage(new[]
            {
                new ClientContractRow("c1", "offered", false, "tr-06-ankara", "tr-05-amasya", "rt-06-05-shortest", "general_freight",
                    "10", "pallet", "348612", "LGC", 2, "", "", null, false, false, 329,
                    new ClientRouting("rt-06-05-shortest", "shortest", "lc_tr_roads_v1", AmasyaNodes, AmasyaEdges, 329, 0, false, 282, 169200))
            }, ""));
            Assert.IsTrue(jobs.Items[0].HasOriginCity);
            Assert.IsTrue(jobs.Items[0].HasDestinationCity);
            Assert.AreEqual(329, jobs.Items[0].DistanceKm);
            Assert.AreEqual(329, jobs.Items[0].WithDelivery("d1", MapJobDeliveryStatus.Active, "", "").DistanceKm);

            var warehouse = new MapWarehouseItem("w1", "starter", "warehouse", "ankara", MapWarehouseSiteStatus.Operational, 1, "", "0", "0", true);
            Assert.IsTrue(warehouse.HasKnownCity);

            Assert.AreEqual("cities.tr-34-istanbul", FacilityHudAdapter.CityKey("istanbul"), "The daily city quest still names İstanbul.");
            Assert.AreEqual("cities.tr-34-istanbul", FacilityHudAdapter.CityKey("tr-34-istanbul"));
        }

        [Test]
        public void Parser_ReadsDistanceAndRoutingAndToleratesTheirAbsence()
        {
            Assert.IsTrue(ClientReadParser.TryContracts(Map("items", new object[]
            {
                Map("contractId", "c-new", "status", "offered", "originCityId", "tr-06-ankara", "destinationCityId", "tr-34-istanbul",
                    "distanceKm", 478L,
                    "routing", Map("routeId", "rt-06-34-shortest", "kind", "shortest", "networkVersion", "lc_tr_roads_v1",
                        "nodeIds", IstanbulNodes, "edgeIds", IstanbulEdges, "distanceKm", 478, "motorwayKm", 478,
                        "mountainPass", true, "driveMinutes", 350, "durationMs", 210000L)),
                Map("contractId", "c-old", "status", "offered", "originCityId", "ankara", "destinationCityId", "izmir"),
                Map("contractId", "c-bad", "status", "offered", "originCityId", "ankara", "destinationCityId", "izmir",
                    "distanceKm", "far", "routing", Map("edgeIds", new object[] { "e-06-71", 5 }))
            }), out var page));

            var fresh = page.Items[0];
            Assert.AreEqual(478, fresh.DistanceKm);
            Assert.IsTrue(fresh.Routing.Present);
            Assert.AreEqual("rt-06-34-shortest", fresh.Routing.RouteId);
            CollectionAssert.AreEqual(IstanbulEdges, fresh.Routing.EdgeIds);
            CollectionAssert.AreEqual(IstanbulNodes, fresh.Routing.NodeIds);
            Assert.AreEqual(478, fresh.Routing.MotorwayKm);
            Assert.IsTrue(fresh.Routing.MountainPass);
            Assert.AreEqual(350, fresh.Routing.DriveMinutes);
            Assert.AreEqual(210000L, fresh.Routing.DurationMs);

            Assert.AreEqual(ClientRouteFields.NoDistance, page.Items[1].DistanceKm);
            Assert.IsFalse(page.Items[1].Routing.Present);
            Assert.AreEqual(ClientRouteFields.NoDistance, page.Items[2].DistanceKm, "A bad distance is absent, not a failed read.");
            Assert.IsFalse(page.Items[2].Routing.Present);

            Assert.IsTrue(ClientReadParser.TryDeliveries(Map("items", new object[]
            {
                Map("deliveryId", "d1", "contractId", "c-new", "status", "active", "originCityId", "tr-06-ankara",
                    "destinationCityId", "tr-34-istanbul", "distanceKm", 478.0,
                    "routing", Map("nodeIds", IstanbulNodes, "edgeIds", IstanbulEdges))
            }), out var deliveries));
            Assert.AreEqual(478, deliveries.Items[0].DistanceKm);
            Assert.IsTrue(deliveries.Items[0].Routing.HasEdges);
        }

        // ---- Routes ----

        [Test]
        public void Route_JoinsForwardCorridorsInOrder()
        {
            var points = new Vector2[MapRoadNetwork.MaxRoutePoints];
            var count = MapRoadNetwork.AssembleRoute(AmasyaNodes, AmasyaEdges, points);
            var expected = 0;
            for (var i = 0; i < AmasyaEdges.Length; i++)
            {
                Assert.IsTrue(MapRoadNetwork.TryGetEdge(AmasyaEdges[i], out var edge));
                expected += edge.Count;
            }

            Assert.AreEqual(expected - (AmasyaEdges.Length - 1), count, "Shared nodes appear once.");
            AssertEnds(points, count, "tr-06-ankara", "tr-05-amasya");
            Assert.IsTrue(MapRoadNetwork.TryGetEdge("e-06-71", out var first));
            Assert.AreEqual(MapRoadNetwork.EdgePoint(first, 1), points[1], "Forward edges keep their order.");
            AssertContinuous(points, count);
        }

        [Test]
        public void Route_ReversesCorridorsStoredAgainstTheDirectionOfTravel()
        {
            var points = new Vector2[MapRoadNetwork.MaxRoutePoints];
            var count = MapRoadNetwork.AssembleRoute(IstanbulNodes, IstanbulEdges, points);
            Assert.Greater(count, IstanbulEdges.Length);
            AssertEnds(points, count, "tr-06-ankara", "tr-34-istanbul");
            Assert.IsTrue(MapRoadNetwork.TryGetEdge("e-gerede-06", out var first));
            Assert.AreEqual("tr-06-ankara", first.B, "Stored Gerede → Ankara, travelled Ankara → Gerede.");
            Assert.AreEqual(MapRoadNetwork.EdgePoint(first, first.Count - 2), points[1]);
            AssertContinuous(points, count);

            // Travelled the other way, the same corridors give the same line backwards.
            var back = new Vector2[MapRoadNetwork.MaxRoutePoints];
            var nodes = (string[])IstanbulNodes.Clone();
            var edges = (string[])IstanbulEdges.Clone();
            System.Array.Reverse(nodes);
            System.Array.Reverse(edges);
            Assert.AreEqual(count, MapRoadNetwork.AssembleRoute(nodes, edges, back));
            for (var i = 0; i < count; i++)
                Assert.AreEqual(points[i], back[count - 1 - i]);
        }

        [Test]
        public void Route_WithoutNodesFollowsTheSharedEnds_AndOldIdsWork()
        {
            var withNodes = new Vector2[MapRoadNetwork.MaxRoutePoints];
            var withoutNodes = new Vector2[MapRoadNetwork.MaxRoutePoints];
            var count = MapRoadNetwork.AssembleRoute(IstanbulNodes, IstanbulEdges, withNodes);
            Assert.AreEqual(count, MapRoadNetwork.AssembleRoute(null, IstanbulEdges, withoutNodes));
            for (var i = 0; i < count; i++)
                Assert.AreEqual(withNodes[i], withoutNodes[i]);

            var legacyNodes = (string[])AmasyaNodes.Clone();
            legacyNodes[0] = "ankara";
            Assert.Greater(MapRoadNetwork.AssembleRoute(legacyNodes, AmasyaEdges, withNodes), 2);
        }

        [Test]
        public void Route_RefusesRoutesItCannotDraw()
        {
            var points = new Vector2[MapRoadNetwork.MaxRoutePoints];
            Assert.AreEqual(0, MapRoadNetwork.AssembleRoute(AmasyaNodes, new[] { "e-06-71", "e-unknown", "e-19-05" }, points), "Unknown edge.");
            Assert.AreEqual(0, MapRoadNetwork.AssembleRoute(null, new[] { "e-06-71", "e-19-05" }, points), "Gap between corridors.");
            Assert.AreEqual(0, MapRoadNetwork.AssembleRoute(new[] { "tr-06-ankara", "tr-19-corum" }, new[] { "e-06-71" }, points), "Node off its edge.");
            Assert.AreEqual(0, MapRoadNetwork.AssembleRoute(AmasyaNodes, new string[0], points));
            Assert.AreEqual(0, MapRoadNetwork.AssembleRoute(AmasyaNodes, AmasyaEdges, new Vector2[4]), "Too long for the buffer.");
        }

        [Test]
        public void Route_WorldLineIsTheProjectedLonLatLine()
        {
            var lonLat = new Vector2[MapRoadNetwork.MaxRoutePoints];
            var world = new Vector2[MapRoadNetwork.MaxRoutePoints];
            var count = MapRoadNetwork.AssembleRoute(AmasyaNodes, AmasyaEdges, lonLat);
            Assert.AreEqual(count, MapRoadNetwork.AssembleWorldRoute(AmasyaNodes, AmasyaEdges, world));
            for (var i = 0; i < count; i++)
                Assert.AreEqual(MapProjection.Project(lonLat[i].y, lonLat[i].x), world[i]);
            var cumulative = new float[MapRoadNetwork.MaxRoutePoints];
            Assert.Greater(MapRouteMesh.Measure(world, cumulative, count), 0f);
            Assert.AreEqual(0f, cumulative[0]);
            for (var i = 1; i < count; i++)
                Assert.GreaterOrEqual(cumulative[i], cumulative[i - 1]);
            var end = MapRouteMesh.PointAt(world, cumulative, count, 1f, out _);
            Assert.AreEqual(world[count - 1], end);
            var start = MapRouteMesh.PointAt(world, cumulative, count, 0f, out _);
            Assert.AreEqual(world[0], start);
        }

        [Test]
        public void Route_LongestRoutesFitTheSlotBuffer()
        {
            // Çanakkale → Hakkari, the shortest route with the most points in the network (16 corridors, 2053 km).
            var nodes = new[]
            {
                "tr-17-canakkale", "tr-10-balikesir", "tr-16-bursa", "tr-j-bozuyuk", "tr-26-eskisehir", "tr-j-sivrihisar", "tr-06-ankara",
                "tr-71-kirikkale", "tr-66-yozgat", "tr-58-sivas", "tr-44-malatya", "tr-23-elazig", "tr-21-diyarbakir", "tr-72-batman",
                "tr-56-siirt", "tr-73-sirnak", "tr-30-hakkari"
            };
            var edges = new[]
            {
                "e-17-10", "e-16-10", "e-bozuyuk-16", "e-bozuyuk-26", "e-sivrihisar-26", "e-06-sivrihisar", "e-06-71", "e-71-66",
                "e-66-58", "e-58-44", "e-23-44", "e-23-21", "e-72-21", "e-56-72", "e-56-73", "e-30-73"
            };
            var points = new Vector2[MapRoadNetwork.MaxRoutePoints];
            var count = MapRoadNetwork.AssembleRoute(nodes, edges, points);
            Assert.AreEqual(218, count);
            Assert.Less(count * 4, MapRoadNetwork.MaxRoutePoints, "Room for longer pinned routes.");
            AssertEnds(points, count, "tr-17-canakkale", "tr-30-hakkari");
            AssertContinuous(points, count);
            Assert.AreEqual(MapRoadNetwork.MaxRoutePoints, MapRouteMesh.MaxPoints);
        }

        [Test]
        public void Distance_IsShownAsTheBackendSentIt()
        {
            var culture = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
            Assert.AreEqual("329 km", MapRouteDistance.Format(329, culture));
            Assert.AreEqual("Ankara → Amasya · 329 km", MapRouteDistance.WithDistance("Ankara → Amasya", 329, culture));
            Assert.AreEqual("Ankara → İzmir", MapRouteDistance.WithDistance("Ankara → İzmir", MapJobsItem.NoDistance, culture));
            Assert.AreEqual("", MapRouteDistance.Format(-1, culture));
        }

        // ---- Corridor meshes ----

        [Test]
        public void Corridors_BuildOneStripPerEdgeSplitByRoadClass()
        {
            var vertices = new List<Vector3>();
            var uv0 = new List<Vector2>();
            var uv1 = new List<Vector2>();
            var uv2 = new List<Vector2>();
            var triangles = new List<int>();
            var motorways = MapRoadNetworkLayer.BuildStrips(true, vertices, uv0, uv1, uv2, triangles);
            var motorwayPoints = 0;
            var statePoints = 0;
            var stateEdges = 0;
            for (var i = 0; i < MapRoadNetwork.Edges.Length; i++)
            {
                if (MapRoadNetwork.Edges[i].Motorway)
                    motorwayPoints += MapRoadNetwork.Edges[i].Count;
                else
                {
                    statePoints += MapRoadNetwork.Edges[i].Count;
                    stateEdges++;
                }
            }

            Assert.AreEqual(23, motorways);
            Assert.AreEqual(motorwayPoints * 2, vertices.Count);
            Assert.AreEqual((motorwayPoints - motorways) * 6, triangles.Count, "Strips never join across corridors.");
            Assert.AreEqual(vertices.Count, uv2.Count);
            Assert.AreEqual(stateEdges, MapRoadNetworkLayer.BuildStrips(false, vertices, uv0, uv1, uv2, triangles));
            Assert.AreEqual(statePoints * 2, vertices.Count);
            Assert.AreEqual(129, stateEdges);
            Assert.IsTrue(MapRoadNetworkLayer.ShowsAt(10f, 10f));
            Assert.IsTrue(MapRoadNetworkLayer.ShowsAt(13.5f, 10f));
            Assert.IsFalse(MapRoadNetworkLayer.ShowsAt(14f, 10f), "Hidden at world framing.");
            Assert.Less(MapRoadNetworkLayer.StateRoadOrder, MapRoadNetworkLayer.MotorwayOrder);
            Assert.Less(MapRoadNetworkLayer.MotorwayOrder, MapRouteLayer.LineOrder, "Route lines draw over the network.");
            Assert.Less(MapRoadNetworkLayer.StateRoadColor.a, 0.5f, "Quiet lines.");
        }

        [Test]
        public void CorridorLayer_BuildsOnceAndTogglesWithoutAllocating()
        {
            var cameraObject = new GameObject("NetworkCamera", typeof(Camera));
            var item = new GameObject(MapRoadNetworkLayer.ObjectName);
            try
            {
                var camera = cameraObject.GetComponent<Camera>();
                camera.orthographic = true;
                var layer = MapRoadNetworkLayer.Create(item, camera);
                Assert.IsNotNull(layer.MotorwayMesh);
                Assert.IsNotNull(layer.StateRoadMesh);
                Assert.Greater(layer.MotorwayMesh.vertexCount, 0);
                Assert.Greater(layer.StateRoadMesh.vertexCount, layer.MotorwayMesh.vertexCount);
                MapFrames.Turkey(out var min, out var max);
                MapViewMath.Fit(min, max, 16f / 9f, MapFrames.TurkeyFocusPadding, out _, out var frame);
                layer.Apply(frame, 1920, 1080, 16f / 9f);
                Assert.IsTrue(layer.LinesVisible);
                layer.Apply(frame * 3f, 1920, 1080, 16f / 9f);
                Assert.IsFalse(layer.LinesVisible);
                Assert.That(() =>
                {
                    for (var i = 0; i < 50; i++)
                        layer.Apply(frame * (i % 2 == 0 ? 1f : 3f), 1920, 1080, 16f / 9f);
                }, Is.Not.AllocatingGCMemory());
            }
            finally
            {
                Object.DestroyImmediate(item);
                Object.DestroyImmediate(cameraObject);
            }
        }

        [Test]
        public void RouteLayer_DrawsANetworkDeliveryAlongItsCorridorsAndAnOldOneStraight()
        {
            var cameraObject = new GameObject("RouteNetworkCamera", typeof(Camera));
            var item = new GameObject(MapRouteLayer.ObjectName);
            try
            {
                var camera = cameraObject.GetComponent<Camera>();
                camera.orthographic = true;
                camera.orthographicSize = 12f;
                var layer = MapRouteLayer.Create(item, camera);
                layer.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.High);
                layer.Sync(MapRoadDeliverySnapshot.Fixture(MapRoadDeliveryStatus.Ready, new[]
                {
                    new MapRoadDeliveryItem("d-net", "c1", MapRoadLifecycle.Active, "tr-06-ankara", "tr-34-istanbul", "truck", "", false,
                        478, new MapRouteRef(IstanbulNodes, IstanbulEdges)),
                    new MapRoadDeliveryItem("d-old", "c2", MapRoadLifecycle.Active, "ankara", "izmir", "truck", "", false)
                }));
                Assert.AreEqual(2, layer.RouteCount);
                var net = layer.SlotKey(0) == "d-net" ? 0 : 1;
                var old = 1 - net;
                var expected = new Vector2[MapRoadNetwork.MaxRoutePoints];
                var count = MapRoadNetwork.AssembleWorldRoute(IstanbulNodes, IstanbulEdges, expected);
                Assert.AreEqual(count, layer.SlotPointCount(net));
                Assert.AreEqual(expected[0], layer.SlotPoint(net, 0));
                Assert.AreEqual(expected[count - 1], layer.SlotPoint(net, count - 1));
                Assert.AreEqual(MapTransportMode.Road, layer.SlotMode(net));
                Assert.AreEqual(MapRouteMesh.StraightPoints, layer.SlotPointCount(old), "Old contracts keep the straight line.");
                Assert.AreEqual(count * 2, layer.SlotMesh(net).vertexCount);

                // Drawing in and travelling along the long line allocate nothing.
                Assert.That(() =>
                {
                    for (var i = 0; i < 60; i++)
                        layer.Tick(1f / 30f);
                }, Is.Not.AllocatingGCMemory());
            }
            finally
            {
                Object.DestroyImmediate(item);
                Object.DestroyImmediate(cameraObject);
            }
        }

        [Test]
        public void Route_AssemblyAndLookupDoNotAllocate()
        {
            var points = new Vector2[MapRoadNetwork.MaxRoutePoints];
            var cumulative = new float[MapRoadNetwork.MaxRoutePoints];
            MapRoadNetwork.AssembleWorldRoute(IstanbulNodes, IstanbulEdges, points);
            TestDelegate lookUp = () =>
            {
                for (var i = 0; i < 20; i++)
                {
                    var count = MapRoadNetwork.AssembleWorldRoute(IstanbulNodes, IstanbulEdges, points);
                    MapRouteMesh.Measure(points, cumulative, count);
                    MapRouteMesh.PointAt(points, cumulative, count, i / 20f, out _);
                    MapCities.TryGet("istanbul", out _);
                    MapCities.Canonical("ankara");
                }
            };
            // Run the measured code once first: its first run JIT-compiles the loop and the route helpers and loads
            // the city id literals, one-time runtime work. The check is that assembling and looking up again allocate nothing.
            lookUp();
            Assert.That(lookUp, Is.Not.AllocatingGCMemory());
        }

        // ---- Europe ----

        [Test]
        public void Europe_IsLockedAndTürkiyeIsNot()
        {
            AssertLocked(42.70d, 23.32d, "BGR");
            AssertLocked(37.98d, 23.73d, "GRC");
            AssertLocked(52.52d, 13.40d, "DEU");
            AssertLocked(48.85d, 2.35d, "FRA");
            AssertLocked(50.45d, 30.52d, "UKR");

            // Thrace beside the border, inland Anatolia and the Asian neighbours stay unlocked.
            Assert.IsFalse(MapLockedRegions.TryLockedCountry(41.67d, 26.56d, out _), "Edirne");
            Assert.IsFalse(MapLockedRegions.TryLockedCountry(42.0d, 26.6d, out _), "Thrace border");
            Assert.IsFalse(MapLockedRegions.TryLockedCountry(39.93d, 32.86d, out _), "Ankara");
            Assert.IsFalse(MapLockedRegions.TryLockedCountry(38.8d, 33.4d, out _), "Tuz Gölü");
            Assert.IsFalse(MapLockedRegions.TryLockedCountry(33.5d, 36.3d, out _), "Damascus");
            Assert.IsFalse(MapLockedRegions.TryLockedCountry(41.7d, 44.8d, out _), "Tbilisi");
            Assert.IsFalse(MapLockedRegions.TryLockedCountry(34.0d, 30.0d, out _), "Open sea");
            Assert.IsFalse(MapLockedRegions.TryLockedCountry(double.NaN, 30.0d, out _));

            // No European city or road data in v2.0, and only road is open.
            for (var i = 0; i < MapCities.All.Length; i++)
                StringAssert.StartsWith("tr-", MapCities.All[i].Id);
            for (var i = 0; i < MapRoadNetwork.Junctions.Length; i++)
                StringAssert.StartsWith("tr-j-", MapRoadNetwork.Junctions[i].Id);
            Assert.IsTrue(MapTransportStyles.OpenInThisVersion(MapTransportMode.Road));
            Assert.IsFalse(MapTransportStyles.OpenInThisVersion(MapTransportMode.Rail));
            Assert.IsFalse(MapTransportStyles.OpenInThisVersion(MapTransportMode.Sea));
            Assert.IsFalse(MapTransportStyles.OpenInThisVersion(MapTransportMode.Air));
        }

        [Test]
        public void Europe_LockedCheckDoesNotAllocate()
        {
            MapLockedRegions.TryLockedCountry(42.70d, 23.32d, out _);
            Assert.That(() =>
            {
                for (var i = 0; i < 20; i++)
                    MapLockedRegions.TryLockedCountry(40d + i * 0.5d, 20d + i, out _);
            }, Is.Not.AllocatingGCMemory());
        }

        static void AssertLocked(double latitude, double longitude, string code)
        {
            Assert.IsTrue(MapLockedRegions.TryLockedCountry(latitude, longitude, out var country), code);
            Assert.AreEqual(code, MapCountryCatalog.All[country].Code);
            Assert.IsTrue(MapLockedRegions.IsLocked(MapCountryCatalog.All[country]));
        }

        // ---- Helpers ----

        static void AssertEnds(Vector2[] points, int count, string origin, string destination)
        {
            Assert.IsTrue(MapCities.TryGet(origin, out var a));
            Assert.IsTrue(MapCities.TryGet(destination, out var b));
            Assert.AreEqual(a.Longitude, points[0].x, 0.02d, origin);
            Assert.AreEqual(a.Latitude, points[0].y, 0.02d, origin);
            Assert.AreEqual(b.Longitude, points[count - 1].x, 0.02d, destination);
            Assert.AreEqual(b.Latitude, points[count - 1].y, 0.02d, destination);
        }

        static void AssertContinuous(Vector2[] points, int count)
        {
            for (var i = 1; i < count; i++)
                Assert.Less(Vector2.Distance(points[i - 1], points[i]), 1.5f, "No jump at point " + i);
        }

        static ClientDeliveryRow Delivery(string id, string origin, string destination, bool routed)
        {
            return new ClientDeliveryRow(
                id, "c-" + id, "active", origin, destination, "", "general_freight",
                new[] { new ClientDeliveryAsset("starter_truck", "truck") },
                "2026-12-12T10:00:00.000Z", "2026-12-12T10:05:00.000Z", false, "", "", "LGC", 2,
                default, false, ClientCompanyScore.NoDelta,
                routed ? 329 : ClientRouteFields.NoDistance,
                routed
                    ? new ClientRouting("rt-06-05-shortest", "shortest", "lc_tr_roads_v1", AmasyaNodes, AmasyaEdges, 329, 0, false, 282, 169200)
                    : default);
        }

        static Dictionary<string, object> Map(params object[] pairs)
        {
            var map = new Dictionary<string, object>();
            for (var i = 0; i < pairs.Length; i += 2)
                map[(string)pairs[i]] = pairs[i + 1];
            return map;
        }
    }
}
