using System.Collections.Generic;
using LogistiCore.Facility;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The truck's articulation (12 December): the cab turns about the kingpin apart from the trailer while the truck
    /// swings into and out of a bay, straight at both ends of every move and never past the limit; the view turns the
    /// cab about the kingpin; nothing allocates per frame. The traffic itself (no overlaps, one docking at a time) with
    /// the articulated boxes is <see cref="FacilityYardTrafficTests"/>.
    /// </summary>
    public class FacilityArticulationTests
    {
        static FacilityYardRoutes Routes => new FacilityTruckYard(FacilityLoopTimings.Default, new FacilityYardTrafficTests.Numbered()).Routes;

        static IEnumerable<FacilityYardMove> AllMoves(FacilityYardRoutes routes)
        {
            for (var place = 0; place < FacilityYardRoutes.PlaceCount; place++)
                yield return routes.ArriveAt(place);
            for (var slot = 0; slot < FacilityYardRoutes.MaxRamps; slot++)
            {
                for (var ramp = 0; ramp < FacilityYardRoutes.MaxRamps; ramp++)
                    yield return routes.WaitingToBay(slot, ramp);
            }

            for (var ramp = 0; ramp < FacilityYardRoutes.MaxRamps; ramp++)
                yield return routes.Departure(ramp);
            for (var slot = 0; slot < FacilityYardRoutes.VisitorPlaces; slot++)
                yield return routes.WaitingDeparture(slot);
        }

        [Test]
        public void EveryMove_StartsAndEndsStraight_AndStaysWithinTheLimit()
        {
            var limit = FacilityYardPath.MaxArticulationDegrees * Mathf.Deg2Rad + 1e-4f;
            foreach (var move in AllMoves(Routes))
            {
                Assert.AreEqual(0f, move.Path.ArticulationAtSeconds(0f), 1e-3f, "straight at the start");
                Assert.AreEqual(0f, move.Path.ArticulationAtSeconds(move.Duration), 1e-3f, "straight at the end");
                Assert.LessOrEqual(move.Path.MaxArticulation, limit);
                for (var i = 0; i <= 40; i++)
                {
                    move.Path.SampleSeconds(move.Duration * i / 40f, out _, out var heading, out var cab);
                    Assert.AreEqual(1f, cab.magnitude, 1e-3f, "the cab heading is a direction");
                    Assert.LessOrEqual(Vector2.Angle(heading, cab) * Mathf.Deg2Rad, limit);
                }
            }
        }

        [Test]
        public void SwingingIntoABay_TurnsTheCabApartFromTheTrailer()
        {
            var routes = Routes;
            for (var ramp = 0; ramp < FacilityYardRoutes.MaxRamps; ramp++)
            {
                var max = routes.GateToBay(ramp).Path.MaxArticulation * Mathf.Rad2Deg;
                Assert.Greater(max, 10f, "the cab visibly turns on the way into ramp " + ramp);
                Assert.Greater(routes.Departure(ramp).Path.MaxArticulation * Mathf.Rad2Deg, 5f, "and on the way out of it");
            }
        }

        [Test]
        public void TheArticulatedBoxes_EqualTheRigidOne_WhenTheCabIsStraight()
        {
            var root = new Vector2(30f, 20f);
            var heading = new Vector2(0.6f, 0.8f);
            var rigid = FacilityYardBox.Truck(root, heading);
            var trailer = FacilityYardBox.Trailer(root, heading);
            var cab = FacilityYardBox.Cab(root, heading, heading);
            var probe = FacilityYardBox.Rect(new Vector2(-100f, -100f), new Vector2(100f, 100f));
            Assert.IsTrue(FacilityYardBox.TruckOverlaps(trailer, cab, probe));

            rigid.Corners(out var a, out var b, out var c, out var d);
            foreach (var corner in new[] { a, b, c, d })
            {
                var dot = FacilityYardBox.Rect(corner - Vector2.one * 0.01f, corner + Vector2.one * 0.01f);
                Assert.IsTrue(FacilityYardBox.TruckOverlaps(trailer, cab, dot), "corner " + corner + " is inside the trailer or the cab");
            }

            var far = FacilityYardBox.Rect(new Vector2(60f, 60f), new Vector2(61f, 61f));
            Assert.AreEqual(rigid.Gap(far), FacilityYardBox.TruckGap(trailer, cab, far), 1e-3f);
        }

        [Test]
        public void StandingTrucks_HaveAStraightCab()
        {
            var yard = new FacilityTruckYard(FacilityLoopTimings.Default, new FacilityYardTrafficTests.Numbered(), 2);
            for (var tick = 0; tick < 4000; tick++)
            {
                yard.Step(0.05f);
                for (var i = 0; i < FacilityTruckYard.MaxTrucks; i++)
                {
                    if (!yard.IsTruckActive(i) || yard.TruckState(i) != FacilityYardTruckState.Docked)
                        continue;
                    yard.TruckPose(i, out _, out var heading, out var cab);
                    Assert.AreEqual(0f, Vector3.Angle(heading, cab), 0.01f, "a docked truck stands straight");
                }
            }
        }

        [Test]
        public void ArticulationDegrees_IsTheSignedAngleFromTrailerToCab()
        {
            var trailer = Vector3.forward;
            var cab = Quaternion.Euler(0f, 20f, 0f) * Vector3.forward;
            Assert.AreEqual(20f, FacilityTruckView.ArticulationDegrees(trailer, cab), 1e-3f);
            Assert.AreEqual(-20f, FacilityTruckView.ArticulationDegrees(cab, trailer), 1e-3f);
            Assert.AreEqual(0f, FacilityTruckView.ArticulationDegrees(trailer, trailer), 1e-3f);
        }

        [Test]
        public void View_TurnsTheCabAboutTheKingpin()
        {
            var root = new GameObject("ArticulationTruck");
            try
            {
                var cab = new GameObject("Cab").transform;
                cab.SetParent(root.transform, false);
                cab.localPosition = FacilityModelKit.CabOffset;
                var view = root.AddComponent<FacilityTruckView>();
                var settings = new SerializedObject(view);
                settings.FindProperty("cab").objectReferenceValue = cab;
                settings.ApplyModifiedPropertiesWithoutUndo();

                var kingpinInCab = FacilityTruckView.KingpinLocal - FacilityModelKit.CabOffset;
                view.Drive(Vector3.zero, Quaternion.identity, 25f, 0f, true);
                Assert.AreEqual(25f, view.ArticulationDegreesNow, 1e-4f);
                var kingpin = root.transform.InverseTransformPoint(cab.TransformPoint(kingpinInCab));
                Assert.AreEqual(0f, Vector3.Distance(FacilityTruckView.KingpinLocal, kingpin), 1e-3f, "the kingpin stays put");
                Assert.AreEqual(25f, Mathf.DeltaAngle(0f, cab.localRotation.eulerAngles.y), 0.01f, "the cab turns by the articulation");

                view.Drive(Vector3.zero, Quaternion.identity, 80f, 0f, true);
                Assert.AreEqual(FacilityYardPath.MaxArticulationDegrees, view.ArticulationDegreesNow, 1e-4f, "never past the limit");

                view.Drive(Vector3.zero, Quaternion.identity, 0f, 0f, true);
                Assert.AreEqual(0f, Vector3.Distance(FacilityModelKit.CabOffset, cab.localPosition), 1e-4f, "back at rest when straight");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void SamplingTheArticulatedPose_DoesNotAllocate()
        {
            var routes = Routes;
            var move = routes.GateToBay(1);
            var yard = new FacilityTruckYard(FacilityLoopTimings.Default, new FacilityYardTrafficTests.Numbered(), 3);
            yard.Step(1f);
            Assert.That(() =>
            {
                for (var i = 0; i < 100; i++)
                {
                    routes.Pose(move, move.Duration * i / 100f, out _, out _, out _);
                    yard.TruckPose(0, out _, out _, out _);
                    yard.TruckBoxes(0, out _, out _);
                }
            }, Is.Not.AllocatingGCMemory());
        }
    }
}
