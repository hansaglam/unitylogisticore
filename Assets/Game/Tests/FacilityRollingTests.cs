using System.Collections.Generic;
using LogistiCore.Facility;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The yard's trucks drive, they do not slide (27 December): on every move each axle goes the way its wheels point, the
    /// truck takes bends at a truck's pace, and nothing jolts.
    /// </summary>
    public class FacilityRollingTests
    {
        const float Step = 1f / 60f;

        static readonly FacilityYardRoutes Routes = new FacilityYardRoutes(FacilityPlotLayout.Default);

        static IEnumerable<(string name, FacilityYardMove move)> Moves()
        {
            for (var place = 0; place < FacilityYardRoutes.PlaceCount; place++)
                yield return ("arrive " + place, Routes.ArriveAt(place));
            for (var slot = 0; slot < FacilityYardRoutes.MaxRamps; slot++)
            {
                for (var ramp = 0; ramp < FacilityYardRoutes.MaxRamps; ramp++)
                    yield return ("wait " + slot + " to bay " + ramp, Routes.WaitingToBay(slot, ramp));
            }

            for (var ramp = 0; ramp < FacilityYardRoutes.MaxRamps; ramp++)
                yield return ("depart " + ramp, Routes.Departure(ramp));
            for (var slot = 0; slot < FacilityYardRoutes.VisitorPlaces; slot++)
                yield return ("visitor leaves " + slot, Routes.WaitingDeparture(slot));
        }

        /// <summary>Metres an axle is dragged across <paramref name="along"/>, and metres it goes in all.</summary>
        static void Add(Vector2 way, Vector2 along, ref float sideways, ref float total, ref float worst)
        {
            total += way.magnitude;
            var across = Mathf.Abs(along.x * way.y - along.y * way.x);
            sideways += across;
            if (way.magnitude > 0.004f)
                worst = Mathf.Max(worst, Mathf.Atan2(across, Mathf.Abs(Vector2.Dot(along, way))) * Mathf.Rad2Deg);
        }

        [Test]
        public void NoAxleIsDraggedSideways()
        {
            foreach (var (name, move) in Moves())
            {
                float cabSide = 0f, cabWay = 0f, cabWorst = 0f, side = 0f, way = 0f, worst = 0f;
                move.Path.SampleSeconds(0f, out var root, out var heading, out var cab);
                for (var t = Step; t <= move.Duration; t += Step)
                {
                    move.Path.SampleSeconds(t, out var nextRoot, out var nextHeading, out var nextCab);
                    var pin = nextRoot + nextHeading * FacilityYardPath.KingpinAhead - root - heading * FacilityYardPath.KingpinAhead;
                    Add(pin, (cab + nextCab).normalized, ref cabSide, ref cabWay, ref cabWorst);
                    var axle = nextRoot - nextHeading * FacilityManoeuvre.AxleBehind - root + heading * FacilityManoeuvre.AxleBehind;
                    Add(axle, (heading + nextHeading).normalized, ref side, ref way, ref worst);
                    root = nextRoot;
                    heading = nextHeading;
                    cab = nextCab;
                }

                Assert.Less(cabSide / cabWay, 0.01f, name + ": the cab goes where it points");
                Assert.Less(cabWorst, 3f, name + ": the cab goes where it points, all the way");
                // Only the fifth ramp and the waiting places by the gate are so tight that the trailer's wheels steer.
                var tight = move.ToPlace == FacilityYardRoutes.BayPlace(4) || (move.ToPlace < 0 && (move.FromPlace == 2 || move.FromPlace == 3));
                Assert.Less(worst, tight ? FacilityManoeuvre.MaxAxleDegrees + 1f : 19f, name + ": the trailer's wheels roll");
                Assert.Less(side / way, tight ? 0.2f : 0.04f, name + ": the trailer follows, it is not dragged");
            }
        }

        [Test]
        public void ATruck_TakesBendsSlowly_AndNeverJolts()
        {
            foreach (var (name, move) in Moves())
            {
                var last = 0f;
                var fastest = 0f;
                move.Path.SampleSeconds(0f, out var root, out var heading, out var cab);
                for (var t = Step; t <= move.Duration; t += Step)
                {
                    move.Path.SampleSeconds(t, out var nextRoot, out var nextHeading, out var nextCab);
                    var speed = (nextRoot + nextHeading * FacilityYardPath.KingpinAhead - root - heading * FacilityYardPath.KingpinAhead).magnitude / Step;
                    fastest = Mathf.Max(fastest, speed);
                    if (t > Step * 1.5f)
                        Assert.Less(Mathf.Abs(speed - last) / Step, 6.5f, name + ": no jolt at " + t.ToString("0.00") + " s");
                    var turn = Vector2.Angle(cab, nextCab) * Mathf.Deg2Rad / Step;
                    Assert.Less(turn * speed, FacilityYardPath.LateralAcceleration * 1.6f, name + ": a truck's pace through the bend at " + t.ToString("0.00") + " s");
                    last = speed;
                    root = nextRoot;
                    heading = nextHeading;
                    cab = nextCab;
                }

                Assert.LessOrEqual(fastest, Routes.ForwardSpeed + 0.1f, name);
            }
        }
    }
}
