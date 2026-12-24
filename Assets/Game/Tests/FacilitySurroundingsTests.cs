using System.Collections.Generic;
using System.Linq;
using LogistiCore.EditorTools;
using LogistiCore.Facility;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The quarter round the plot (side street, neighbours' depots, street lamps) and the fence's wire: scenery that stays
    /// off the trucks' ground, never hides the lanes, the turning area or the main road from the camera, and stays plainer
    /// and darker than the ramps. Yard metres (x east, y south from the plot's north-west corner).
    /// </summary>
    public class FacilitySurroundingsTests
    {
        static FacilityYardRoutes _routes;

        /// <summary>Built once: planning every truck path takes about a second.</summary>
        static FacilityYardRoutes Routes => _routes ?? (_routes = new FacilityYardRoutes(FacilityPlotLayout.Default));

        /// <summary>True when a block of height <paramref name="height"/> on [min, max] hides ground point <paramref name="point"/> from the camera.</summary>
        static bool Hides(Vector2 min, Vector2 max, float height, Vector2 point)
        {
            // The camera looks north-east from above: what stands at (x, y) hides the ground at (x + t, y − t), so the
            // block hides the point when the line back from it, (x − t, y + t), meets the block within its reach.
            var from = Mathf.Max(0f, Mathf.Max(point.x - max.x, min.y - point.y));
            var to = Mathf.Min(height * FacilitySurroundings.HiddenReach, Mathf.Min(point.x - min.x, max.y - point.y));
            return from <= to;
        }

        /// <summary>The ground a player follows trucks on: the lanes with the turning area, and the main road beside the plot.</summary>
        static IEnumerable<Vector2> TruckGround()
        {
            var routes = Routes;
            for (var x = 0f; x <= routes.PlotWidth; x += 1f)
            {
                for (var y = 38f; y <= 46f; y += 1f)
                    yield return new Vector2(x, y);
            }

            for (var y = -20f; y <= 80f; y += 1f)
            {
                for (var x = routes.RoadX - FacilityYardRoutes.RoadHalfWidth; x <= routes.RoadX + FacilityYardRoutes.RoadHalfWidth; x += 1f)
                    yield return new Vector2(x, y);
            }
        }

        [Test]
        public void HiddenReach_IsTheFacilityCamerasOwnAngle()
        {
            // A point at height 1 lands on the same view point as the ground HiddenReach north-east of its foot.
            var routes = Routes;
            var foot = new Vector2(40f, 40f);
            var behind = foot + new Vector2(FacilitySurroundings.HiddenReach, -FacilitySurroundings.HiddenReach);
            var top = FacilityCameraFraming.ViewOffset(routes.ToWorld(foot, 1f), Vector2.zero, 0f, FacilitySceneSetup.CameraPitch, FacilitySceneSetup.CameraYaw);
            var ground = FacilityCameraFraming.ViewOffset(routes.ToWorld(behind), Vector2.zero, 0f, FacilitySceneSetup.CameraPitch, FacilitySceneSetup.CameraYaw);
            Assert.AreEqual(ground.x, top.x, 0.01f);
            Assert.AreEqual(ground.y, top.y, 0.01f);
        }

        [Test]
        public void Depots_StandAcrossTheStreets_AndHideNoTruckGround()
        {
            var routes = Routes;
            var ground = TruckGround().ToArray();
            Assert.GreaterOrEqual(FacilitySurroundings.DepotCount, 3);
            var west = 0;
            for (var i = 0; i < FacilitySurroundings.DepotCount; i++)
            {
                var depot = FacilitySurroundings.Depot(i);
                var acrossTheRoad = depot.Max.x < routes.RoadX - FacilityYardRoutes.RoadHalfWidth - 1f;
                var acrossTheStreet = depot.Min.y > FacilitySurroundings.StreetSouth + FacilitySurroundings.FootwayWidth + 1f;
                Assert.IsTrue(acrossTheRoad || acrossTheStreet, "depot " + i + " stands across a street");
                if (acrossTheRoad)
                    west++;
                Assert.Less(depot.Top, FacilityStructureModels.WarehouseHeight, "lower than our own building");

                for (var x = depot.Min.x; x <= depot.Max.x; x += 1f)
                {
                    for (var y = depot.Min.y; y <= depot.Max.y; y += 1f)
                    {
                        if (routes.Zones.Covers(new Vector2(x, y)))
                            Assert.Fail("depot " + i + " stands on the trucks' ground at " + x + ", " + y);
                    }
                }

                // Half a metre more for the units on the roof.
                foreach (var point in ground)
                {
                    if (Hides(depot.Min, depot.Max, depot.Top + 0.5f, point))
                        Assert.Fail("depot " + i + " hides the trucks' ground at " + point);
                }
            }

            Assert.Greater(west, 0, "depots across the main road");
            Assert.Less(west, FacilitySurroundings.DepotCount, "and across the side street");
        }

        [Test]
        public void SideStreet_RunsOutsideTheFence_AndIsNoTrucksWay()
        {
            var routes = Routes;
            var north = FacilitySurroundings.StreetNorth - FacilitySurroundings.FootwayWidth;
            Assert.Greater(north, routes.PlotHeight + 1f, "a strip of grass between the fence and the street");
            // From the main road's kerb on: the junction itself is the main road, where trucks turn.
            for (var x = 1f; x < routes.PlotWidth + 60f; x += 2f)
            {
                for (var y = north; y <= FacilitySurroundings.StreetSouth; y += 1f)
                {
                    if (routes.Zones.Covers(new Vector2(x, y)))
                        Assert.Fail("a truck claims the side street at " + x + ", " + y);
                }
            }

            Assert.IsTrue(FacilitySurroundings.OnSideStreet(new Vector2(30f, 54f), 0f));
            Assert.IsFalse(FacilitySurroundings.OnSideStreet(new Vector2(30f, routes.PlotHeight), 0f));
        }

        [Test]
        public void StreetLamps_StandBesideTheStreets_AndLightThem()
        {
            var routes = Routes;
            Assert.GreaterOrEqual(FacilitySurroundings.LampCount, 4);
            var ground = TruckGround().Where(p => p.x >= 0f).ToArray();
            for (var i = 0; i < FacilitySurroundings.LampCount; i++)
            {
                var lamp = FacilitySurroundings.Lamp(i);
                var foot = new FacilityYardBox(lamp.Foot, Vector2.right, 0.2f, 0.2f);
                // The main road's zones reach far past its kerb, so a post beside it is checked against the trucks themselves.
                var nearest = float.MaxValue;
                foreach (var truck in FacilityYardDecorTests.Footprints)
                    nearest = Mathf.Min(nearest, truck.Gap(foot));
                Assert.GreaterOrEqual(nearest, FacilityYardDecorTests.MoveClearance, "lamp " + i + " out of every truck's way");
                var side = lamp.Foot.x < 0f;
                if (side)
                {
                    Assert.Less(lamp.Foot.x, routes.RoadX - FacilityYardRoutes.RoadHalfWidth - 0.5f, "on the main road's far side");
                    Assert.Greater(lamp.LightCenter.x, routes.RoadX - FacilityYardRoutes.RoadHalfWidth, "its light on the road");
                }
                else
                {
                    Assert.Greater(lamp.Foot.y, FacilitySurroundings.StreetSouth, "on the street's far side");
                    Assert.That(lamp.LightCenter.y, Is.InRange(FacilitySurroundings.StreetNorth, FacilitySurroundings.StreetSouth), "its light on the street");
                    var half = Vector2.one * 0.5f;
                    foreach (var point in ground)
                    {
                        if (Hides(lamp.Foot - half, lamp.Foot + half, FacilitySurroundings.LampHeight, point))
                            Assert.Fail("lamp " + i + " stands before the lanes at " + point);
                    }
                }

                for (var d = 0; d < FacilitySurroundings.DepotCount; d++)
                    Assert.Greater(FacilitySurroundings.Depot(d).Box.Gap(foot), 1f, "lamp " + i + " and depot " + d);
            }

            // The ramps stay the brightest place: the street light is weaker and cool, the ramp lamps are warm.
            var street = FacilityEffectsSetup.StreetLightColor;
            var ramp = FacilityEffectsSetup.RampLampColor;
            Assert.Greater(street.b, street.r, "cool");
            Assert.Greater(ramp.r, ramp.b, "warm");
            Assert.Less(street.a * street.grayscale, ramp.a * ramp.grayscale * 0.6f, "well below the ramp lamps");
        }

        [Test]
        public void Trees_StandClearOfTheStreetTheDepotsAndTheLamps()
        {
            for (var i = 0; i < FacilityYardDecor.TreeCount; i++)
            {
                var tree = FacilityYardDecor.Tree(i);
                var crown = 1.6f * tree.Scale;
                var box = new FacilityYardBox(tree.Position, Vector2.right, crown, crown);
                if (tree.Position.x > Routes.RoadX)
                    Assert.IsFalse(FacilitySurroundings.OnSideStreet(tree.Position, crown), "tree " + i + " at " + tree.Position + " off the side street");
                for (var d = 0; d < FacilitySurroundings.DepotCount; d++)
                    Assert.Greater(FacilitySurroundings.Depot(d).Box.Gap(box), 0.2f, "tree " + i + " at " + tree.Position + " and depot " + d);
                for (var l = 0; l < FacilitySurroundings.LampCount; l++)
                    Assert.Greater(new FacilityYardBox(FacilitySurroundings.Lamp(l).Foot, Vector2.right, 0.2f, 0.2f).Gap(box), 0.1f, "tree " + i + " and lamp " + l);
            }
        }

        [Test]
        public void Models_StandOnTheGround_AndStayCheap()
        {
            var container = FacilityModelBlueprints.Container();
            Assert.AreEqual(FacilityYardDecor.ContainerLength, container.Bounds.size.x, 0.01f);
            Assert.AreEqual(FacilityYardDecor.ContainerWidth, container.Bounds.size.z, 0.01f);
            Assert.AreEqual(FacilityYardDecor.ContainerHeight, container.Bounds.max.y, 0.01f, "the next one stands on it");
            var trailer = FacilityModelBlueprints.FlatTrailer();
            Assert.AreEqual(FacilityYardDecor.TrailerHalfLength * 2f, trailer.Bounds.size.z, 0.01f);
            Assert.Less(trailer.Bounds.max.y, FacilityModelKit.TrailerSize.y * 0.65f, "an empty flatbed is low");
            var depot = FacilityModelBlueprints.Depot(22f, 11f, 5f);
            Assert.AreEqual(22f, depot.Bounds.size.x, 0.01f);
            Assert.AreEqual(11f, depot.Bounds.size.z, 0.01f);
            var lamp = FacilityModelBlueprints.StreetLamp();
            foreach (var model in new[] { container, trailer, depot, lamp })
            {
                Assert.AreEqual(0f, model.Bounds.min.y, 0.01f, model.Slot + " stands on the ground");
                Assert.LessOrEqual(model.PartCount, 20, model.Slot);
            }
        }

        [Test]
        public void FenceWireMaterial_IsPlainSeeThrough_SoUnityDoesNotRewriteIt()
        {
            var material = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Facility/Generated/FacilityFenceWire.mat");
            Assert.AreEqual((float)UnityEngine.Rendering.BlendMode.SrcAlpha, material.GetFloat("_SrcBlend"));
            Assert.AreEqual((float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha, material.GetFloat("_DstBlend"));
            Assert.AreEqual(0f, material.GetFloat("_BlendModePreserveSpecular"));
            Assert.IsFalse(material.IsKeywordEnabled("_ALPHAPREMULTIPLY_ON"));
        }

        [Test]
        public void FenceWire_IsSeeThrough_WithPostsAndRails_AndTilesAlongTheFence()
        {
            const int size = FacilityGroundTextures.WireSize;
            var pixels = FacilityGroundTextures.WirePixels(size);
            CollectionAssert.AreEqual(pixels, FacilityGroundTextures.WirePixels(size), "the same every run");
            Assert.AreEqual(255, pixels[size / 2 * size].a, "a post on the tile's edge");
            Assert.AreEqual(255, pixels[size / 2 * size + size - 1].a, "and on the other, so tiles join in one post");
            Assert.Greater(pixels[(size - 2) * size + size / 2].a, 150, "the top rail");
            var clear = 0;
            var wire = 0;
            for (var y = size / 8; y < size - size / 8; y++)
            {
                for (var x = size / 8; x < size - size / 8; x++)
                {
                    if (pixels[y * size + x].a == 0)
                        clear++;
                    else
                        wire++;
                }
            }

            Assert.Greater(clear, wire * 3, "mostly open: a thin wire, not a wall");
            Assert.Greater(wire, 0);
        }
    }
}
