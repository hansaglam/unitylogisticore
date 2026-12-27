using System.Collections.Generic;
using LogistiCore.Facility;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The yard of a signed-in player with no contract waiting: a visitor's truck drives in, stands and leaves, and a forklift
    /// carries a pallet out and back. All of it is scenery: the HUD shows none of it, and the player's own trucks always go
    /// first. Fake read-model data, no emulator.
    /// </summary>
    public class FacilityQuietYardTests
    {
        const float Tick = 0.05f;

        readonly List<Object> _made = new List<Object>();

        sealed class Store
        {
            public MapJobsSnapshot Snapshot = List();
            public string Uid = "player_1";

            public MapJobsSnapshot Read() => Snapshot;

            public string ReadUid() => Uid;
        }

        static MapJobsItem Row(string contractId)
        {
            return new MapJobsItem(contractId, MapJobContractStatus.Accepted, false, "istanbul", "ankara", "lc_dev_general_freight_v1", "12",
                "synthetic_units", "600", "LGC", 2, "", MapJobDeliveryStatus.None, "", "");
        }

        static MapJobsSnapshot List(params MapJobsItem[] rows)
        {
            return new MapJobsSnapshot(MapJobsStatus.Ready, rows, "", MapJobCategory.Active, false);
        }

        static FacilityContractShipmentSource Source(Store store)
        {
            return new FacilityContractShipmentSource(store.Read, new FakeFacilityContract(), store.ReadUid, new FacilityServedSet());
        }

        static FacilityTruckYard Yard(Store store, int ramps, out FacilityContractShipmentSource source)
        {
            var contracts = Source(store);
            var yard = new FacilityTruckYard(FacilityLoopTimings.Default, contracts, ramps);
            yard.TruckDeparted += contracts.MarkServed;
            source = contracts;
            return yard;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var item in _made)
            {
                if (item != null)
                    Object.DestroyImmediate(item);
            }

            _made.Clear();
        }

        [Test]
        public void Quiet_OnlySignedIn_WithAKnownListAndNothingWaiting()
        {
            var store = new Store();
            var yard = Yard(store, 2, out _);
            Assert.IsTrue(yard.IsQuiet, "signed in, nothing accepted");

            store.Snapshot = List(Row("c1"));
            Assert.IsFalse(yard.IsQuiet, "a contract waits");

            foreach (var status in new[] { MapJobsStatus.Loading, MapJobsStatus.Error })
            {
                var unknown = Yard(new Store { Snapshot = new MapJobsSnapshot(status, new MapJobsItem[0], "", MapJobCategory.Active, false) }, 2, out _);
                Assert.IsFalse(unknown.IsQuiet, status + ": the list is not known");
            }

            var signedOut = Yard(new Store { Uid = "" }, 2, out _);
            Assert.IsFalse(signedOut.IsQuiet, "signed out the demo runs");
            for (var i = 0; i < 2000; i++)
            {
                signedOut.Step(Tick);
                Assert.AreEqual(0, signedOut.VisitorCount);
            }
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(5)]
        public void QuietYard_VisitorsComeStandAndLeave_AndTouchNothingThePlayerIsShown(int ramps)
        {
            var yard = Yard(new Store(), ramps, out _);
            var events = 0;
            yard.DockStateChanged += (_, __) => events++;
            yard.LoadCompleted += _ => events++;
            yard.TruckDeparted += _ => events++;
            yard.QueueChanged += () => events++;
            var seen = new HashSet<FacilityYardTruckState>();
            var slots = new HashSet<int>();
            var visits = 0;
            var last = 0;
            var most = 0;
            var empty = 0;
            for (var tick = 0; tick < 6000; tick++)
            {
                yard.Step(Tick);
                Assert.AreEqual(-1, yard.FocusTruck);
                Assert.IsNull(yard.ActiveShipment);
                Assert.AreEqual(0, yard.QueueCount);
                for (var r = 0; r < ramps; r++)
                {
                    Assert.AreEqual(FacilityDockState.Free, yard.RampState(r));
                    Assert.AreEqual(0f, yard.RampLoadProgress(r));
                    Assert.IsNull(yard.RampShipment(r));
                }

                var count = yard.VisitorCount;
                Assert.LessOrEqual(count, FacilityTruckYard.MaxVisitors(ramps));
                most = Mathf.Max(most, count);
                if (count > last)
                    visits++;
                last = count;
                if (count == 0)
                    empty++;
                for (var t = 0; t < FacilityTruckYard.MaxTrucks; t++)
                {
                    if (!yard.IsTruckActive(t))
                        continue;
                    Assert.IsTrue(yard.IsVisitor(t));
                    Assert.IsNull(yard.TruckShipment(t));
                    seen.Add(yard.TruckState(t));
                    if (yard.TruckState(t) != FacilityYardTruckState.Departing)
                    {
                        Assert.Less(yard.TruckSlot(t), ramps, "it stands at a painted waiting place");
                        slots.Add(yard.TruckSlot(t));
                    }
                }
            }

            Assert.AreEqual(0, events, "no ramp, load, departure or waiting line event");
            Assert.AreEqual(0, yard.TrucksServed);
            CollectionAssert.AreEquivalent(new[] { FacilityYardTruckState.ToQueue, FacilityYardTruckState.Queued, FacilityYardTruckState.Departing }, seen);
            Assert.Greater(slots.Count, 1, "they take turns at the places");
            Assert.AreEqual(FacilityTruckYard.MaxVisitors(ramps), most);
            Assert.That(visits, Is.InRange(5, 16), "now and then, in five minutes");
            Assert.Less(empty * Tick, 60f, "seconds of five minutes with nobody in the yard");
        }

        static IEnumerable<int> Ramps()
        {
            for (var ramps = 2; ramps <= FacilityTruckYard.MaxRamps; ramps++)
                yield return ramps;
        }

        [TestCaseSource(nameof(Ramps))]
        public void ContractsTurningUpAtAnyTime_NoTruckTouchesAnother_AndEveryContractIsServed(int ramps)
        {
            var store = new Store();
            var yard = Yard(store, ramps, out _);
            var structures = FacilityYardTrafficTests.Structures(yard.Routes);
            var boxes = new FacilityYardBox[FacilityTruckYard.MaxTrucks];
            var cabs = new FacilityYardBox[FacilityTruckYard.MaxTrucks];
            var random = new System.Random(ramps * 7 + 1);
            var rows = new List<MapJobsItem>();
            var next = random.Next(200, 900);
            var together = 0;
            var finished = 0;
            for (var tick = 0; tick < 9000 || (yard.TrucksServed < rows.Count && tick < 24000); tick++)
            {
                finished = tick;
                if (tick == next && tick < 9000)
                {
                    // One to five contracts at once, then a pause long enough for the yard to go quiet now and then.
                    var many = random.Next(1, 6);
                    for (var i = 0; i < many; i++)
                        rows.Add(Row("c" + rows.Count));
                    store.Snapshot = List(rows.ToArray());
                    next += random.Next(400, 2600);
                }

                yard.Step(Tick);
                Assert.LessOrEqual(yard.DockingCount, 1);
                var visitors = yard.VisitorCount;
                var others = 0;
                for (var i = 0; i < boxes.Length; i++)
                {
                    if (!yard.IsTruckActive(i))
                        continue;
                    if (!yard.IsVisitor(i))
                        others++;
                    yard.TruckBoxes(i, out boxes[i], out cabs[i]);
                    for (var s = 0; s < structures.Count; s++)
                        Assert.IsFalse(FacilityYardBox.TruckOverlaps(boxes[i], cabs[i], structures[s]), "truck " + i + " in structure " + s + " at " + tick * Tick + " s");
                    for (var j = 0; j < i; j++)
                    {
                        if (yard.IsTruckActive(j))
                        {
                            Assert.IsFalse(
                                FacilityYardBox.TruckOverlaps(boxes[i], cabs[i], boxes[j]) || FacilityYardBox.TruckOverlaps(boxes[i], cabs[i], cabs[j]),
                                "trucks " + j + " and " + i + " overlap at " + tick * Tick + " s");
                        }
                    }
                }

                if (visitors > 0 && others > 0)
                    together++;
            }

            TestContext.WriteLine(ramps + " ramps: " + rows.Count + " contracts served by " + finished * Tick + " s");
            Assert.AreEqual(rows.Count, yard.TrucksServed, "every contract's truck left, and no visitor was counted");
            Assert.Greater(rows.Count, 5);
            Assert.Greater(together, 0, "the run has visitors and the player's trucks on site at once");
        }

        /// <summary>Seconds from a contract turning up until its truck stands at a ramp.</summary>
        static float SecondsToDock(FacilityTruckYard yard, out int ramp)
        {
            for (var seconds = 0f; seconds < 120f; seconds += Tick)
            {
                yard.Step(Tick);
                if (yard.ActiveShipment != null && yard.DockState == FacilityDockState.Docked)
                {
                    ramp = yard.FocusRamp;
                    return seconds;
                }
            }

            ramp = -1;
            return float.PositiveInfinity;
        }

        [TestCase(2)]
        [TestCase(5)]
        public void AContractTurningUpDuringAVisit_DocksAtItsRamp_AndAStandingVisitorIsNeverInItsWay(int ramps)
        {
            var worst = 0f;
            var standing = 0;
            var driving = 0;
            // Whatever the visitors are doing: every half second of a visit from the gate and back to it.
            for (var at = 1f; at <= 100f; at += 0.5f)
            {
                var store = new Store();
                var yard = Yard(store, ramps, out _);
                yard.Step(at);
                var moving = false;
                for (var t = 0; t < FacilityTruckYard.MaxTrucks; t++)
                    moving |= yard.TruckMove(t) != null;
                // In an empty yard it drives in as soon as the gate's gap is over, straight to ramp 1.
                var alone = yard.Timings.ArrivalGapSeconds - yard.GateElapsed + yard.Routes.GateToBay(0).Duration;
                var visitors = yard.VisitorCount;
                store.Snapshot = List(Row("c1"));
                var seconds = SecondsToDock(yard, out var ramp);
                Assert.AreEqual(0, ramp, "ramp 1, as in an empty yard, at " + at + " s");
                if (moving)
                    driving++;
                else if (visitors > 0)
                    standing++;
                if (!moving)
                    Assert.AreEqual(alone, seconds, 0.11f, "a standing visitor is in nobody's way, at " + at + " s");
                worst = Mathf.Max(worst, seconds - alone);
            }

            Assert.Greater(standing, 5, "the run meets standing visitors");
            Assert.Greater(driving, 5, "and driving ones");
            Assert.LessOrEqual(worst, LongestDrive(ramps), "at most a visitor already driving ends its drive first");
            TestContext.WriteLine(ramps + " ramps: held up at most " + worst.ToString("0.0") + " s");
        }

        static float LongestDrive(int ramps)
        {
            var routes = Yard(new Store(), ramps, out _).Routes;
            var longest = 0f;
            for (var s = 0; s < FacilityYardRoutes.VisitorPlaces; s++)
                longest = Mathf.Max(longest, routes.GateToWaiting(s).Duration, routes.WaitingDeparture(s).Duration);
            return longest;
        }

        [TestCase(2)]
        [TestCase(5)]
        public void AContractThatComesWithARead_IsNeverHeldUpByAVisitor(int ramps)
        {
            var standing = 0;
            // The read that brings it: any of the first eight, answered after up to three seconds.
            for (var read = 2; read <= 9; read++)
            {
                for (var answer = 0f; answer <= 3f; answer += 1.5f)
                {
                    var store = new Store();
                    var driver = Driver(store);
                    var yard = driver.Yard;
                    yard.SetRampCount(ramps);
                    while (driver.Refresh.RefreshCount < read)
                        driver.Tick(Tick);
                    for (var s = 0f; s < answer; s += Tick)
                        driver.Tick(Tick);

                    for (var t = 0; t < FacilityTruckYard.MaxTrucks; t++)
                        Assert.IsNull(yard.TruckMove(t), "nobody is on the lanes when read " + read + " is answered");
                    standing += yard.VisitorCount;
                    var alone = yard.Timings.ArrivalGapSeconds - yard.GateElapsed + yard.Routes.GateToBay(0).Duration;
                    store.Snapshot = List(Row("c1"));
                    var seconds = 0f;
                    for (; yard.RampState(0) != FacilityDockState.Docked && seconds < 90f; seconds += Tick)
                        driver.Tick(Tick);
                    Assert.AreEqual(alone, seconds, 0.11f, "read " + read + ", answered after " + answer + " s");
                    TearDown();
                }
            }

            Assert.Greater(standing, 0, "the run meets standing visitors");
        }

        [Test]
        public void WhileAContractIsAbout_NoVisitorSetsOff()
        {
            var store = new Store();
            var yard = Yard(store, 2, out _);
            Assert.IsTrue(yard.BeginVisitor(0f));
            store.Snapshot = List(Row("c1"), Row("c2"));
            while (yard.TrucksServed < 2)
            {
                Assert.AreEqual(1, yard.VisitorCount);
                Assert.AreEqual(FacilityYardTruckState.Queued, yard.TruckState(0), "it stays where it stands");
                yard.Step(Tick);
            }

            var left = false;
            for (var i = 0; i < 800 && !left; i++)
            {
                yard.Step(Tick);
                left = !yard.IsVisitor(0);
            }

            Assert.IsTrue(left, "and leaves once the player's trucks are gone");
        }

        [Test]
        public void QuietYard_LandsOnTheSameStateWhateverTheStepSize()
        {
            var a = Yard(new Store(), 5, out _);
            var b = Yard(new Store(), 5, out _);
            for (var i = 0; i < 200; i++)
            {
                a.Step(1f);
                for (var k = 0; k < 10; k++)
                    b.Step(0.1f);
                for (var t = 0; t < FacilityTruckYard.MaxTrucks; t++)
                {
                    Assert.AreEqual(a.TruckState(t), b.TruckState(t), "truck " + t + " at " + i + " s");
                    Assert.AreEqual(a.TruckElapsed(t), b.TruckElapsed(t), 0.02f, "truck " + t + " at " + i + " s");
                }
            }
        }

        [Test]
        public void OpeningVisitor_OnlyInAQuietYard_AndSignedOutTheyGo()
        {
            Assert.IsFalse(Yard(new Store { Uid = "" }, 2, out _).BeginVisitor(5f), "signed out");
            Assert.IsFalse(Yard(new Store { Snapshot = List(Row("c1")) }, 2, out _).BeginVisitor(5f), "a contract waits");

            var yard = Yard(new Store(), 2, out _);
            Assert.IsTrue(yard.BeginVisitor(5f));
            Assert.IsFalse(yard.BeginVisitor(5f), "one is enough");
            Assert.AreEqual(1, yard.VisitorCount);
            Assert.AreEqual(5f, yard.TruckElapsed(0), 0.0001f);
            Assert.AreEqual(0, yard.RemoveDemoTrucks(), "a visitor is no demo truck");
            Assert.AreEqual(1, yard.RemoveVisitors());
            Assert.AreEqual(0, yard.VisitorCount);
            Assert.IsFalse(yard.IsTruckActive(0));
        }

        // ----- The forklifts' errands -----

        [TestCase(2, 1)]
        [TestCase(3, 1)]
        [TestCase(5, 2)]
        public void Errands_CarryAPalletOutAndBack_RampByRamp(int ramps, int atOnce)
        {
            var yard = Yard(new Store(), ramps, out _);
            var errands = new FacilityPalletErrands(FacilityLoopTimings.Default);
            var used = new HashSet<int>();
            var most = 0;
            var stood = 0f;
            for (var tick = 0; tick < 2400; tick++)
            {
                yard.Step(Tick);
                errands.Step(Tick, yard);
                most = Mathf.Max(most, errands.Count);
                for (var r = 0; r < FacilityTruckYard.MaxRamps; r++)
                {
                    if (!errands.IsOut(r))
                    {
                        Assert.IsFalse(errands.PalletStands(r));
                        continue;
                    }

                    Assert.Less(r, ramps);
                    used.Add(r);
                    Assert.AreEqual(FacilityDockState.Free, yard.RampState(r), "the ramp still reads as free");
                    Assert.AreEqual(0f, yard.RampLoadProgress(r));
                    // The pallet is on the forks or on the dock, never both and never neither while it is out.
                    errands.Pose(r, out var state, out var progress);
                    FacilityForklift.ForkMotion(state, progress, out _, out _, out var onForks);
                    Assert.AreNotEqual(onForks, errands.PalletStands(r), state + " " + progress);
                    if (errands.PalletStands(r))
                        stood += Tick;
                }
            }

            Assert.AreEqual(atOnce, most);
            Assert.AreEqual(ramps, used.Count, "the ramps take turns");
            Assert.Greater(stood, 10f);
        }

        [TestCase(2)]
        [TestCase(5)]
        public void Errands_AreDone_BeforeTheContractsTruckDocks_AndTurnRoundWithoutAJump(int ramps)
        {
            var seen = 0;
            for (var at = 1; at <= 60; at++)
            {
                var store = new Store();
                var yard = Yard(store, ramps, out _);
                var errands = new FacilityPalletErrands(FacilityLoopTimings.Default);
                for (var s = 0f; s < at; s += Tick)
                {
                    yard.Step(Tick);
                    errands.Step(Tick, yard);
                }

                if (errands.Count > 0)
                    seen++;
                store.Snapshot = List(Row("c1"));
                var before = new Vector3[ramps];
                for (var r = 0; r < ramps; r++)
                    before[r] = Position(errands, yard, r);
                for (var s = 0f; s < 60f; s += Tick)
                {
                    yard.Step(Tick);
                    errands.Step(Tick, yard);
                    for (var r = 0; r < ramps; r++)
                    {
                        var now = Position(errands, yard, r);
                        Assert.Less(Vector3.Distance(before[r], now), 0.25f, "ramp " + r + " at " + at + " + " + s + " s");
                        before[r] = now;
                        if (yard.RampState(r) == FacilityDockState.Docked)
                            Assert.IsFalse(errands.IsOut(r), "the dock is clear when the truck stands there");
                    }

                    if (yard.DockState == FacilityDockState.Docked)
                        break;
                }

                Assert.AreEqual(FacilityDockState.Docked, yard.DockState);
                Assert.AreEqual(0, errands.Count, "no errand while the player's own truck is served");
            }

            Assert.Greater(seen, 10);
        }

        static Vector3 Position(FacilityPalletErrands errands, FacilityTruckYard yard, int ramp)
        {
            var routes = yard.Routes;
            if (!errands.IsOut(ramp))
                return routes.ForkliftPickup(ramp);
            errands.Pose(ramp, out var state, out var progress);
            FacilityForklift.Pose(state, progress, routes.ForkliftPickup(ramp), routes.ForkliftStage(ramp), out var position, out _);
            return position;
        }

        [Test]
        public void AnyTruckNeedsLongerToTheRamp_ThanAnErrandNeedsToEnd()
        {
            var yard = Yard(new Store(), 5, out _);
            var pass = new FacilityPalletErrands(FacilityLoopTimings.Default).PassSeconds;
            for (var r = 0; r < FacilityYardRoutes.MaxRamps; r++)
            {
                Assert.Greater(yard.Routes.GateToBay(r).Duration, pass + 1f, "from the gate to ramp " + r);
                for (var s = 0; s < FacilityYardRoutes.MaxRamps; s++)
                    Assert.Greater(yard.Routes.WaitingToBay(s, r).Duration, pass + 1f, "from place " + s + " to ramp " + r);
            }
        }

        [Test]
        public void Errand_DrivesThroughAnOpenDoor()
        {
            var yard = Yard(new Store(), 2, out _);
            var errands = new FacilityPalletErrands(FacilityLoopTimings.Default);
            var openness = 0f;
            var hold = 0f;
            var passed = 0;
            var door = yard.Routes.Door(0);
            for (var tick = 0; tick < 1200; tick++)
            {
                yard.Step(Tick);
                errands.Step(Tick, yard);
                openness = FacilityDockDoor.Step(openness, FacilityDockDoor.HoldOpen(errands.IsOut(0), ref hold, Tick), Tick);
                // The pallet on the forks is the first and the counterweight the last part through; the model faces −Z.
                var z = Position(errands, yard, 0).z;
                if (z - 1.8f > door.z || z + 1.4f < door.z)
                    continue;
                passed++;
                Assert.AreEqual(1f, openness, 0.001f, "the door is up at " + tick * Tick + " s");
            }

            Assert.Greater(passed, 20);
        }

        // ----- In the scene -----

        FacilityTruckLoopDriver Driver(Store store)
        {
            var root = new GameObject("QuietYard");
            _made.Add(root);
            var truck = Child(root, "Truck").AddComponent<FacilityTruckView>();
            var cab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cab.name = "Cab";
            cab.transform.SetParent(truck.transform, false);
            var paint = new Material(Shader.Find("Universal Render Pipeline/Simple Lit")) { name = FacilityTruckView.CabPaintMaterial };
            _made.Add(paint);
            cab.GetComponent<Renderer>().sharedMaterial = paint;
            var view = new SerializedObject(truck);
            view.FindProperty("cab").objectReferenceValue = cab.transform;
            view.ApplyModifiedPropertiesWithoutUndo();

            var forklift = Child(root, "Forklift").AddComponent<FacilityForkliftView>();
            var forks = Child(forklift.gameObject, "Forks");
            var pallet = Child(forks, "Pallet");
            pallet.SetActive(false);
            var fork = new SerializedObject(forklift);
            fork.FindProperty("forks").objectReferenceValue = forks.transform;
            fork.FindProperty("pallet").objectReferenceValue = pallet;
            fork.ApplyModifiedPropertiesWithoutUndo();

            var driver = Child(root, "Loop").AddComponent<FacilityTruckLoopDriver>();
            var serialized = new SerializedObject(driver);
            serialized.FindProperty("truck").objectReferenceValue = truck;
            serialized.FindProperty("forklift").objectReferenceValue = forklift;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            driver.SetShipmentSource(Source(store));
            return driver;
        }

        static GameObject Child(GameObject parent, string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent.transform, false);
            return child;
        }

        [Test]
        public void Hud_ShowsNothingOfTheScenery_AndTheVisitorWearsAnotherPaint()
        {
            var store = new Store();
            var driver = Driver(store);
            var hud = new FacilityHudAdapter(driver);
            var visitorSeen = false;
            var palletSeen = false;
            for (var tick = 0; tick < 1500; tick++)
            {
                driver.Tick(Tick);
                Assert.IsFalse(hud.TryGetShipment(out _), "no active delivery card");
                Assert.IsFalse(hud.IsDemo, "no demo mark");
                Assert.IsFalse(driver.IsTruckVisible, "no label over a truck");
                for (var r = 0; r < 2; r++)
                {
                    Assert.IsTrue(hud.TryGetRamp(r, out var ramp));
                    Assert.IsFalse(ramp.HasTruck, "the ramp reads as free");
                    Assert.AreEqual(0f, ramp.LoadProgress);
                    Assert.IsFalse(hud.TryGetRampShipment(r, out _, out var demo) || demo);
                }

                for (var t = 0; t < FacilityTruckYard.MaxTrucks; t++)
                {
                    if (!driver.Yard.IsVisitor(t))
                        continue;
                    visitorSeen = true;
                    Assert.IsTrue(driver.TruckView(t).gameObject.activeSelf);
                    Assert.IsTrue(driver.TruckView(t).CabPainted);
                }

                palletSeen |= driver.Errands.PalletStands(0) || driver.Errands.PalletStands(1);
            }

            Assert.IsTrue(visitorSeen);
            Assert.IsTrue(palletSeen);

            // The player's own truck afterwards is red again, whichever pooled truck it is.
            store.Snapshot = List(Row("c1"));
            for (var tick = 0; tick < 1200 && driver.ActiveShipment == null; tick++)
                driver.Tick(Tick);
            Assert.IsNotNull(driver.ActiveShipment);
            Assert.IsTrue(hud.TryGetShipment(out _));
            Assert.IsFalse(driver.TruckView(driver.Yard.FocusTruck).CabPainted);
        }

        [Test]
        public void CabModel_HasThePaintTheVisitorsChange()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Facility/Models/Default/TruckCab.prefab");
            Assert.IsNotNull(model);
            var painted = 0;
            foreach (var part in model.GetComponentsInChildren<Renderer>(true))
            {
                foreach (var material in part.sharedMaterials)
                {
                    if (material != null && material.name == FacilityTruckView.CabPaintMaterial)
                        painted++;
                }
            }

            Assert.Greater(painted, 0);
        }

        [Test]
        public void QuietYard_AllocatesNothingPerFrame()
        {
            var driver = Driver(new Store());
            var ticks = 0;
            for (; ticks < 2400; ticks++)
                driver.Tick(Tick);
            Assert.That(() =>
            {
                for (var i = 0; i < 1200; i++)
                    driver.Tick(Tick);
            }, Is.Not.AllocatingGCMemory());
        }
    }
}
