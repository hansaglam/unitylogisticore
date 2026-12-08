using System;
using LogistiCore.Facility;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    public class FacilityTruckRouteTests
    {
        const float Epsilon = 0.001f;
        const float Staging = 8.8f;
        const float Radius = 4f;
        const float Travel = 44f;

        static readonly Vector3 Docked = new Vector3(-4f, 0.5f, -7.2f);

        static void AssertNear(Vector3 expected, Vector3 actual)
        {
            Assert.Less(Vector3.Distance(expected, actual), Epsilon, "expected " + expected + " but was " + actual);
        }

        [Test]
        public void Arrival_DrivesInTurnsAndBacksOntoTheRamp()
        {
            var route = FacilityTruckRoute.Arrival(Docked, Staging, Radius, Travel);

            Assert.AreEqual(3, route.SegmentCount);
            Assert.AreEqual(2, route.LegCount, "forward, then reverse");
            Assert.AreEqual(Travel + Mathf.PI * Radius * 0.5f + Staging, route.Length, Epsilon);

            route.Sample(0f, out var position, out var heading);
            AssertNear(new Vector3(Docked.x + Radius + Travel, Docked.y, Docked.z - Staging + Radius), position);
            AssertNear(Vector3.left, heading);

            // The truck stops at the staging point in front of the ramp, cab still facing away from it.
            var reverseStart = route.LegStartTime(1);
            Assert.Greater(reverseStart, 0f);
            Assert.Less(reverseStart, 1f);
            route.Sample(reverseStart, out position, out heading);
            AssertNear(new Vector3(Docked.x, Docked.y, Docked.z - Staging), position);
            AssertNear(FacilityTruckRoute.DockedHeading, heading);
            route.Sample(reverseStart - 0.001f, out var before, out _);
            route.Sample(reverseStart + 0.001f, out var after, out _);
            Assert.Less(Vector3.Distance(before, position), 0.01f);
            Assert.Less(Vector3.Distance(after, position), 0.01f);

            route.Sample(1f, out position, out heading);
            AssertNear(Docked, position);
            AssertNear(FacilityTruckRoute.DockedHeading, heading);
            AssertNear(Docked, route.End);
        }

        [Test]
        public void Departure_PullsOffTheRampAndLeavesEast()
        {
            var route = FacilityTruckRoute.Departure(Docked, Staging, Radius, Travel);

            Assert.AreEqual(1, route.LegCount);
            Assert.AreEqual(Staging + Mathf.PI * Radius * 0.5f + Travel, route.Length, Epsilon);
            AssertNear(Docked, route.Start);

            route.Sample(0f, out var position, out var heading);
            AssertNear(Docked, position);
            AssertNear(FacilityTruckRoute.DockedHeading, heading);

            route.Sample(1f, out position, out heading);
            AssertNear(new Vector3(Docked.x + Radius + Travel, Docked.y, Docked.z - Staging - Radius), position);
            AssertNear(Vector3.right, heading);
        }

        [Test]
        public void Routes_KeepTheHeadingSmoothAndTheTruckOnTheGround()
        {
            var routes = new[]
            {
                FacilityTruckRoute.Arrival(Docked, Staging, Radius, Travel),
                FacilityTruckRoute.Departure(Docked, Staging, Radius, Travel)
            };

            foreach (var route in routes)
            {
                route.Sample(0f, out var previousPosition, out var previousHeading);
                var travelled = 0f;
                const int samples = 2000;
                for (var i = 1; i <= samples; i++)
                {
                    route.Sample(i / (float)samples, out var position, out var heading);
                    Assert.AreEqual(Docked.y, position.y, Epsilon);
                    Assert.AreEqual(1f, heading.magnitude, Epsilon);
                    Assert.Less(Vector3.Angle(previousHeading, heading), 5f, "the cab never flips, also where the truck reverses");
                    travelled += Vector3.Distance(previousPosition, position);
                    previousPosition = position;
                    previousHeading = heading;
                }

                Assert.AreEqual(route.Length, travelled, 0.05f);
            }
        }

        [Test]
        public void Sample_ClampsTime()
        {
            var route = FacilityTruckRoute.Arrival(Docked, Staging, Radius, Travel);

            route.Sample(-1f, out var below, out _);
            route.Sample(float.NaN, out var nan, out _);
            route.Sample(3f, out var above, out _);

            AssertNear(route.Start, below);
            AssertNear(route.Start, nan);
            AssertNear(Docked, above);
        }

        [Test]
        public void TruckRotation_LeavesTheDockedTruckAsBuilt()
        {
            Assert.Less(Quaternion.Angle(Quaternion.identity, FacilityTruckRoute.TruckRotation(FacilityTruckRoute.DockedHeading)), 0.01f);

            // Cab on local -Z: heading west turns the cab to world -X.
            var west = FacilityTruckRoute.TruckRotation(Vector3.left);
            AssertNear(Vector3.left, west * Vector3.back);
            Assert.Less(Quaternion.Angle(Quaternion.identity, FacilityTruckRoute.TruckRotation(Vector3.zero)), 0.01f);
        }

        [Test]
        public void Builder_RejectsDegenerateSegments()
        {
            Assert.Throws<ArgumentException>(() => new FacilityTruckRoute.Builder(Vector3.zero).LineTo(Vector3.zero));
            Assert.Throws<ArgumentException>(() => new FacilityTruckRoute.Builder(Vector3.zero).ArcAround(Vector3.zero, 90f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FacilityTruckRoute.Builder(Vector3.zero).ArcAround(Vector3.right, 0f));
            Assert.Throws<InvalidOperationException>(() => new FacilityTruckRoute.Builder(Vector3.zero).Build());
            Assert.Throws<ArgumentOutOfRangeException>(() => FacilityTruckRoute.Arrival(Docked, Staging, 0f, Travel));
            Assert.Throws<ArgumentOutOfRangeException>(() => FacilityTruckRoute.Departure(Docked, float.NaN, Radius, Travel));
        }

        [Test]
        public void Builder_ArcsTurnTheRequestedWay()
        {
            var route = new FacilityTruckRoute.Builder(new Vector3(2f, 0f, 0f))
                .ArcAround(Vector3.zero, -90f)
                .Build();

            route.Sample(1f, out var position, out var heading);
            AssertNear(new Vector3(0f, 0f, -2f), position);
            AssertNear(Vector3.left, heading);
        }
    }
}
