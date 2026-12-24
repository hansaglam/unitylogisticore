using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Facility;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The v3.1 yard's traffic rules, checked by sampling: every truck move clears the structures and the trucks parked
    /// at other places, claims every zone it touches, and a running yard (2..5 ramps) never lets two trucks overlap, never
    /// drives one into a structure, and never has two trucks docking at once. Boxes are the trucks' real footprints
    /// (oriented boxes in yard space, <see cref="FacilityYardBox"/>).
    /// </summary>
    public class FacilityYardTrafficTests
    {
        const float SampleSeconds = 0.02f;

        /// <summary>Hands out a new contract each call, so every truck carries its own id.</summary>
        internal sealed class Numbered : IFacilityShipmentSource
        {
            int _calls;

            public FacilityShipment Next()
            {
                _calls++;
                return new FacilityShipment("C" + _calls, "cargo.general", "Ankara", "ankara", 10, isDemo: false);
            }
        }

        /// <summary>Least clearance between a moving truck and a truck parked at another place, metres.</summary>
        const float ParkedClearance = 0.25f;

        static FacilityYardRoutes Routes => new FacilityTruckYard(FacilityLoopTimings.Default, new Numbered()).Routes;

        static IEnumerable<object[]> Moves()
        {
            for (var place = 0; place < FacilityYardRoutes.PlaceCount; place++)
                yield return new object[] { "arrive " + place, place };
            for (var s = 0; s < FacilityYardRoutes.MaxRamps; s++)
            {
                for (var r = 0; r < FacilityYardRoutes.MaxRamps; r++)
                    yield return new object[] { "wait " + s + " to bay " + r, 100 + s * 10 + r };
            }

            for (var r = 0; r < FacilityYardRoutes.MaxRamps; r++)
                yield return new object[] { "depart " + r, 200 + r };
            for (var s = 0; s < FacilityYardRoutes.VisitorPlaces; s++)
                yield return new object[] { "visitor leaves " + s, 300 + s };
        }

        static FacilityYardMove MoveFor(FacilityYardRoutes routes, int code)
        {
            if (code >= 300)
                return routes.WaitingDeparture(code - 300);
            if (code >= 200)
                return routes.Departure(code - 200);
            if (code >= 100)
                return routes.WaitingToBay((code - 100) / 10, (code - 100) % 10);
            return routes.ArriveAt(code);
        }

        /// <summary>Everything trucks must never touch, in yard space: buildings, wings, ramps, cold room, fences and scenery.</summary>
        internal static List<FacilityYardBox> Structures(FacilityYardRoutes routes)
        {
            var c = routes.Layout.CellSize;
            var list = new List<FacilityYardBox>
            {
                CellBox(FacilityV3Layout.Building, c),
                CellBox(FacilityV3Layout.ColdRoomSlot, c)
            };
            for (var slot = 1; slot <= FacilityV3Layout.MaxRamps; slot++)
            {
                list.Add(CellBox(FacilityV3Layout.Ramp(slot), c));
                if (FacilityV3Layout.TryGetWing(slot, out var wing))
                    list.Add(CellBox(wing, c));
            }

            for (var i = 0; i < FacilityYardScenery.Count; i++)
                list.Add(FacilityYardScenery.Box(i, c));
            return list;
        }

        static FacilityYardBox CellBox(ClientFacilityRect rect, float c)
        {
            return FacilityYardBox.Rect(new Vector2(rect.X * c, rect.Y * c), new Vector2(rect.XMax * c, rect.YMax * c));
        }

        [TestCaseSource(nameof(Moves))]
        public void EveryMove_ClearsStructuresAndOtherParkedTrucks(string name, int code)
        {
            var routes = Routes;
            var move = MoveFor(routes, code);
            var structures = Structures(routes);
            var steps = Mathf.CeilToInt(move.Duration / SampleSeconds);
            for (var i = 0; i <= steps; i++)
            {
                // The articulated truck: the trailer's box and the cab's, turned about the kingpin.
                move.Path.SampleSeconds(move.Duration * i / steps, out var root, out var heading, out var cabHeading);
                var trailer = FacilityYardBox.Trailer(root, heading);
                var cab = FacilityYardBox.Cab(root, heading, cabHeading);
                for (var s = 0; s < structures.Count; s++)
                    Assert.IsFalse(FacilityYardBox.TruckOverlaps(trailer, cab, structures[s]), name + ": hits structure " + s + " at " + (i * SampleSeconds).ToString("0.00") + " s, root " + root);

                for (var place = 0; place < FacilityYardRoutes.PlaceCount; place++)
                {
                    if (place == move.FromPlace || place == move.ToPlace)
                        continue;
                    var parked = FacilityYardBox.Truck(routes.ParkedRoot(place), Vector2.up);
                    Assert.GreaterOrEqual(FacilityYardBox.TruckGap(trailer, cab, parked), ParkedClearance, name + ": too close to the truck parked at place " + place + " at " + (i * SampleSeconds).ToString("0.00") + " s");
                }
            }
        }

        [TestCaseSource(nameof(Moves))]
        public void EveryMove_ClaimsEveryZoneItTouches_AndNoOtherParkedPlace(string name, int code)
        {
            var routes = Routes;
            var move = MoveFor(routes, code);
            var zones = routes.Zones;
            var bits = zones.NewBits();
            var steps = Mathf.CeilToInt(move.Duration / SampleSeconds);
            for (var i = 0; i <= steps; i++)
            {
                move.Path.SampleSeconds(move.Duration * i / steps, out var root, out var heading, out var cabHeading);
                var trailer = FacilityYardBox.Trailer(root, heading);
                var cab = FacilityYardBox.Cab(root, heading, cabHeading);
                System.Array.Clear(bits, 0, bits.Length);
                foreach (var box in new[] { trailer, cab })
                {
                    box.Corners(out var a, out var b, out var cc, out var d);
                    Assert.IsTrue(zones.Covers(a) && zones.Covers(b) && zones.Covers(cc) && zones.Covers(d), name + ": leaves the zoned ground at " + root);
                    zones.Mark(box, bits);
                }

                for (var w = 0; w < bits.Length; w++)
                    Assert.AreEqual(bits[w], bits[w] & move.Claim.Full[w], name + ": a touched zone is not claimed");
            }

            for (var place = 0; place < FacilityYardRoutes.PlaceCount; place++)
            {
                if (place == move.FromPlace || place == move.ToPlace)
                    continue;
                Assert.IsFalse(FacilityYardZones.Intersects(move.Claim.Full, routes.ParkedClaim(place)), name + " claims the zone of place " + place + ", so a truck parked there would block it forever");
            }
        }

        [Test]
        public void ParkedPlaces_KeepAFixedSafeGap()
        {
            var routes = Routes;
            for (var a = 0; a < FacilityYardRoutes.PlaceCount; a++)
            {
                var boxA = FacilityYardBox.Truck(routes.ParkedRoot(a), Vector2.up);
                for (var b = a + 1; b < FacilityYardRoutes.PlaceCount; b++)
                {
                    var boxB = FacilityYardBox.Truck(routes.ParkedRoot(b), Vector2.up);
                    Assert.GreaterOrEqual(boxA.Gap(boxB), 4f + 2f * (2f - FacilityYardRoutes.HalfWidth) - 0.01f, "places " + a + " and " + b);
                }

                Assert.IsFalse(FacilityYardZones.Intersects(routes.ParkedClaim(a), routes.ParkedClaim((a + 1) % FacilityYardRoutes.PlaceCount)));
            }
        }

        [Test]
        public void Moves_EndAtTheLanesGate_AndTheMainRoad()
        {
            var routes = Routes;
            for (var place = 0; place < FacilityYardRoutes.PlaceCount; place++)
            {
                routes.ArriveAt(place).Path.StartPose(out var start, out var heading);
                Assert.AreEqual(routes.TruckLaneX, start.x, 0.001f, "trucks come down the main road in its right-hand lane");
                Assert.Less(start.y, 0f, "north of the plot");
                Assert.AreEqual(1f, heading.y, 0.001f, "heading south");
                routes.ArriveAt(place).Path.EndPose(out var end, out var endHeading);
                Assert.AreEqual(routes.ParkedRoot(place).x, end.x, 0.001f);
                Assert.AreEqual(routes.ParkedRoot(place).y, end.y, 0.001f);
                Assert.AreEqual(1f, endHeading.y, 0.001f, "parked cab south");
            }

            for (var r = 0; r < FacilityYardRoutes.MaxRamps; r++)
            {
                routes.Departure(r).Path.EndPose(out var end, out var heading);
                Assert.AreEqual(routes.TruckLaneX, end.x, 0.001f);
                Assert.Greater(end.y, routes.PlotHeight, "south of the plot");
                Assert.AreEqual(1f, heading.y, 0.001f);
            }
        }

        [Test]
        public void Arrivals_UseTheEntryLane_DeparturesTheExitLane()
        {
            var routes = Routes;
            var c = routes.Layout.CellSize;
            var entryMin = FacilityV3Layout.EntryLane.Y * c;
            var entryMax = FacilityV3Layout.EntryLane.YMax * c;
            var exitMin = FacilityV3Layout.ExitLane.Y * c;
            var exitMax = FacilityV3Layout.ExitLane.YMax * c;
            Assert.That(routes.EntryLaneY, Is.InRange(entryMin, entryMax));
            Assert.That(routes.ExitLaneY, Is.InRange(exitMin, exitMax));

            for (var place = 0; place < FacilityYardRoutes.PlaceCount; place++)
            {
                var move = routes.ArriveAt(place);
                for (var i = 0; i <= 400; i++)
                {
                    move.Path.Sample(i / 400f, out var root, out var heading);
                    if (root.x > routes.GateX + 1f && root.y > entryMin)
                        Assert.Less(FacilityYardBox.Truck(root, heading).Center.y + 0.01f, entryMax, "arrival " + place + " stays north of the exit lane");
                }
            }

            for (var r = 0; r < FacilityYardRoutes.MaxRamps; r++)
            {
                var move = routes.Departure(r);
                var onExit = false;
                for (var i = 0; i <= 400; i++)
                {
                    move.Path.Sample(i / 400f, out var root, out var heading);
                    if (Mathf.Abs(root.y - routes.ExitLaneY) < 0.01f && heading.x < -0.99f)
                        onExit = true;
                }

                Assert.IsTrue(onExit, "departure " + r + " drives west along the exit lane");
            }
        }

        static IEnumerable<object[]> Yards()
        {
            for (var ramps = 2; ramps <= FacilityTruckYard.MaxRamps; ramps++)
            {
                yield return new object[] { ramps, 0 };
                yield return new object[] { ramps, 1 };
            }
        }

        static FacilityLoopTimings TimingsFor(int variant)
        {
            return variant == 0
                ? FacilityLoopTimings.Default
                : new FacilityLoopTimings(0.5f, 2, 0.4f, 0.6f, 0.4f, 1.5f);
        }

        [TestCaseSource(nameof(Yards))]
        public void RunningYard_NeverOverlapsTrucks_OrStructures_AndDocksOneAtATime(int ramps, int variant)
        {
            var yard = new FacilityTruckYard(TimingsFor(variant), new Numbered(), ramps);
            var routes = yard.Routes;
            var structures = Structures(routes);
            var boxes = new FacilityYardBox[FacilityTruckYard.MaxTrucks];
            var cabs = new FacilityYardBox[FacilityTruckYard.MaxTrucks];
            var active = new bool[FacilityTruckYard.MaxTrucks];
            var maxQueue = 0;
            var rampsUsed = new bool[ramps];
            const float step = 0.05f;
            for (var tick = 0; tick < 12000; tick++)
            {
                yard.Step(step);
                Assert.LessOrEqual(yard.DockingCount, 1, "two trucks docking at once at " + tick * step + " s");
                for (var i = 0; i < boxes.Length; i++)
                {
                    active[i] = yard.IsTruckActive(i);
                    if (!active[i])
                        continue;
                    yard.TruckBoxes(i, out boxes[i], out cabs[i]);
                    if (yard.TruckState(i) == FacilityYardTruckState.Docked)
                        rampsUsed[yard.TruckRamp(i)] = true;
                    for (var s = 0; s < structures.Count; s++)
                        Assert.IsFalse(FacilityYardBox.TruckOverlaps(boxes[i], cabs[i], structures[s]), "truck " + i + " in structure " + s + " at " + tick * step + " s");
                    for (var j = 0; j < i; j++)
                    {
                        if (active[j])
                        {
                            var overlap = FacilityYardBox.TruckOverlaps(boxes[i], cabs[i], boxes[j]) || FacilityYardBox.TruckOverlaps(boxes[i], cabs[i], cabs[j]);
                            Assert.IsFalse(overlap, "trucks " + j + " and " + i + " overlap at " + tick * step + " s (" + yard.TruckState(j) + ", " + yard.TruckState(i) + ")");
                        }
                    }
                }

                maxQueue = Mathf.Max(maxQueue, yard.QueueCount);
                Assert.LessOrEqual(yard.QueueCount, ramps);
            }

            Assert.Greater(yard.TrucksServed, 10, "the yard keeps moving");
            for (var r = 0; r < ramps; r++)
                Assert.IsTrue(rampsUsed[r], "ramp " + r + " is used");
            Assert.Greater(maxQueue, 0, "trucks wait at the waiting places when the ramps are busy");
        }

        [Test]
        public void Step_LandsOnTheSameStateWhateverTheStepSize()
        {
            var a = new FacilityTruckYard(FacilityLoopTimings.Default, new Numbered(), 4);
            var b = new FacilityTruckYard(FacilityLoopTimings.Default, new Numbered(), 4);
            for (var i = 0; i < 300; i++)
            {
                a.Step(1f);
                for (var k = 0; k < 10; k++)
                    b.Step(0.1f);
            }

            Assert.AreEqual(a.TrucksServed, b.TrucksServed);
            for (var i = 0; i < FacilityTruckYard.MaxTrucks; i++)
            {
                Assert.AreEqual(a.TruckState(i), b.TruckState(i), "truck " + i);
                Assert.AreEqual(a.TruckRamp(i), b.TruckRamp(i), "truck " + i);
                Assert.AreEqual(a.TruckSlot(i), b.TruckSlot(i), "truck " + i);
                Assert.AreEqual(a.TruckElapsed(i), b.TruckElapsed(i), 0.01f, "truck " + i + " (" + a.TruckState(i) + ")");
            }
        }
    }
}
