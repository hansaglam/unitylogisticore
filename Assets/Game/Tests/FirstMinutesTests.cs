using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// First minutes (31 Dec, owner: "oyun demo gibi olmasın"): the rules behind the curtain over the empty bars, the
    /// demo company that no longer shows where a player can sign in, and the free truck parked at the headquarters.
    /// </summary>
    public sealed class FirstMinutesTests
    {
        [Test]
        public void Curtain_IsUpFromTheWelcomeToTheHeadquarters_AndNeverForAReturningPlayer()
        {
            foreach (var step in new[] { FirstRunStep.WaitWelcome, FirstRunStep.Welcome, FirstRunStep.Company, FirstRunStep.Headquarters })
                Assert.IsTrue(FirstRunCurtain.Next(false, step, false), step.ToString());
            foreach (var step in new[] { FirstRunStep.WaitSignIn, FirstRunStep.WaitSetup, FirstRunStep.Wait, FirstRunStep.Founder, FirstRunStep.Connection })
            {
                Assert.IsTrue(FirstRunCurtain.Next(true, step, false), step + " keeps it between two screens");
                Assert.IsFalse(FirstRunCurtain.Next(false, step, false), step + " does not bring it to a returning player");
                Assert.IsTrue(FirstRunCurtain.Next(false, step, true), step + " with one of the screens open");
            }

            Assert.IsFalse(FirstRunCurtain.Next(true, FirstRunStep.Guide, false), "the guide points at the tabs: they are there");
        }

        [Test]
        public void DemoCompany_WaitsWhileAPlayerCanSignIn()
        {
            foreach (var phase in new[] { ClientBackendPhase.Idle, ClientBackendPhase.Starting, ClientBackendPhase.Ready })
            {
                Assert.IsTrue(MapTopHud.CanCome(phase, true), phase.ToString());
                Assert.IsFalse(MapTopHud.CanCome(phase, false), phase + " in a build without a server");
            }
        }

        [Test]
        public void ParkedTruck_StandsThereOnlyWhileATruckIsFree()
        {
            var road = MapRoadDeliverySnapshot.Loading();
            Assert.IsTrue(MapParkedTruck.AnyFree(Fleet(Truck(true, "")), road));
            Assert.IsFalse(MapParkedTruck.AnyFree(Fleet(Truck(false, "a1")), road), "at work");
            Assert.IsFalse(MapParkedTruck.AnyFree(Fleet(), road), "no truck");
            Assert.IsFalse(MapParkedTruck.AnyFree(MapFleetSnapshot.Loading(), road), "not read yet");
        }

        /// <summary>From the closest view to the whole country: it never stands on another city's mark where a side is free.</summary>
        [Test]
        public void ParkedTruck_KeepsClearOfTheOtherCities_AndDoesNotHopAboutInAZoom()
        {
            var near = MapFrames.MinimumOrthographicSize(844f / 390f) * 2f / 390f;
            var roads = new System.Collections.Generic.List<Vector2[]>();
            for (var i = 0; i < MapCities.All.Length; i++)
            {
                MapParkedTruck.Roads(i, roads);
                var place = MapParkedTruck.Pick(i, roads, near, -1);
                Assert.That(place, Is.InRange(0, roads.Count - 1), MapCities.All[i].Id + " has a road out");
                var home = MapProjection.Project(MapCities.All[i].Latitude, MapCities.All[i].Longitude);
                Assert.Less(Vector2.Distance(home, roads[place][0]), near, MapCities.All[i].Id + ": the road starts at the city");
                Assert.IsTrue(MapParkedTruck.Stand(roads[place], near, out var middle, out _), MapCities.All[i].Id + ": the road is longer than the truck");
                Assert.Greater(Vector2.Distance(home, middle) / near, 20f, MapCities.All[i].Id + ": beside its mark");
                for (var k = 0; k < MapCities.All.Length; k++)
                {
                    if (k == i)
                        continue;
                    var other = MapProjection.Project(MapCities.All[k].Latitude, MapCities.All[k].Longitude);
                    Assert.Greater(Vector2.Distance(middle, other) / near, 10f, MapCities.All[i].Id + " over " + MapCities.All[k].Id);
                }

                Assert.AreEqual(place, MapParkedTruck.Pick(i, roads, near * 1.01f, place), MapCities.All[i].Id + " stays put");
            }
        }

        static MapFleetSnapshot Fleet(params MapFleetAsset[] assets)
        {
            return MapFleetSnapshot.Fixture(MapFleetStatus.Ready, assets);
        }

        static MapFleetAsset Truck(bool available, string assignment)
        {
            return new MapFleetAsset("t1", MapFleetKind.Truck, "Anadolu 12", MapFleetAssetStatus.Operational, available, assignment, "", "", false, 0d, false, 0d);
        }
    }
}
