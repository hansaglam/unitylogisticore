using System.Collections.Generic;
using LogistiCore.Facility;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The animated facility parts as components: the walking workers follow a hired count (pooled, capped), the ramp's
    /// roll-up door shapes itself from its openness with its top edge fixed, and the gate barriers turn their arms. The
    /// timing rules themselves are checked against the running yard in <see cref="FacilityYardAnimationTests"/>.
    /// </summary>
    public class FacilityAnimatedPartsTests
    {
        readonly List<Object> _made = new List<Object>();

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

        GameObject Make(string name)
        {
            var item = new GameObject(name);
            _made.Add(item);
            return item;
        }

        FacilityWorkers MakeWorkers(int pool)
        {
            var root = Make("Workers");
            var walkers = new Transform[pool];
            for (var i = 0; i < pool; i++)
            {
                walkers[i] = new GameObject("Worker " + (i + 1)).transform;
                walkers[i].SetParent(root.transform, false);
            }

            var workers = root.AddComponent<FacilityWorkers>();
            var serialized = new SerializedObject(workers);
            var list = serialized.FindProperty("workers");
            list.arraySize = pool;
            for (var i = 0; i < pool; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = walkers[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return workers;
        }

        static int Active(FacilityWorkers workers)
        {
            var count = 0;
            foreach (Transform child in workers.transform)
            {
                if (child.gameObject.activeSelf)
                    count++;
            }

            return count;
        }

        [Test]
        public void Workers_ShowTheWholePoolUntilBound_ThenTheHiredCount()
        {
            var workers = MakeWorkers(FacilityYardDecor.WorkerCount);
            workers.Tick(0.1f);
            Assert.IsFalse(workers.IsBound);
            Assert.AreEqual(FacilityYardDecor.WorkerCount, workers.VisibleCount, "the generated scene shows every walker");
            Assert.AreEqual(FacilityYardDecor.WorkerCount, Active(workers));

            var hired = 2;
            workers.BindHiredCount(() => hired);
            Assert.AreEqual(2, workers.VisibleCount, "read at once on binding");
            Assert.AreEqual(2, Active(workers));
            Assert.IsTrue(workers.transform.GetChild(0).gameObject.activeSelf, "the first walkers in order show");
            Assert.IsTrue(workers.transform.GetChild(1).gameObject.activeSelf);

            hired = 12;
            workers.Tick(FacilityWorkers.CountPollSeconds * 0.5f);
            Assert.AreEqual(2, Active(workers), "the count is polled, not read every frame");
            workers.Tick(FacilityWorkers.CountPollSeconds);
            Assert.AreEqual(FacilityWorkers.MaxVisible, workers.VisibleCount, "capped at the visible maximum");
            Assert.AreEqual(FacilityWorkers.MaxVisible, Active(workers));

            hired = 0;
            workers.Tick(FacilityWorkers.CountPollSeconds);
            Assert.AreEqual(0, Active(workers), "no staff, nobody walks");

            workers.BindHiredCount(null);
            Assert.AreEqual(FacilityYardDecor.WorkerCount, Active(workers), "unbound shows the pool again");
        }

        [Test]
        public void Workers_PlaceOnlyTheShownWalkers_OnTheirLoops()
        {
            var workers = MakeWorkers(FacilityYardDecor.WorkerCount);
            workers.BindHiredCount(() => 1);
            var hidden = workers.transform.GetChild(3);
            var before = hidden.position;
            workers.Tick(0.5f);
            Assert.AreEqual(before, hidden.position, "a hidden walker is not moved");

            var shown = workers.transform.GetChild(0);
            workers.Pose(0, 0.5f, out var yard, out _);
            Assert.AreEqual(FacilityPlotLayout.DefaultOrigin.x + yard.x, shown.position.x, 1e-3f);
            Assert.AreEqual(FacilityPlotLayout.DefaultOrigin.z - yard.y, shown.position.z, 1e-3f);
        }

        [Test]
        public void HiredCount_ReadsTheStaffSourcesRoster()
        {
            Assert.AreEqual(0, FacilityShell.HiredCount(null));
            var demo = new FacilityDemoStaffSource();
            Assert.IsTrue(demo.TryGetRoster(out var roster));
            Assert.AreEqual(roster.TotalHired, FacilityShell.HiredCount(demo), "the demo roster's hired staff walk");
            Assert.AreEqual(2, FacilityShell.HiredCount(demo));
        }

        [Test]
        public void DockDoor_IsAddedToEveryRamp_AndRollsUpUnderItsFixedTopEdge()
        {
            var ramp = Make("Ramp");
            var layout = FacilityPlotLayout.Default;
            var rect = FacilityV3Layout.Ramp(1);
            ramp.transform.position = layout.RectCenter(rect);
            FacilityStructureModels.BuildRamp(ramp.transform, layout.CellSize, rect.W, rect.H, new FacilityBuildMaterials());

            var door = ramp.GetComponent<FacilityDockDoor>();
            Assert.IsNotNull(door, "the ramp model carries its door animator");
            Assert.AreSame(ramp.transform.Find("Door"), door.Door);
            Assert.IsTrue(FacilityStructureModels.IsDoorPart("Door"));
            Assert.IsTrue(FacilityStructureModels.IsDoorPart("Slat3"));
            Assert.IsFalse(FacilityStructureModels.IsDoorPart("DoorFrame"));
            Assert.AreEqual(0, FacilityDockDoor.RampAt(new FacilityYardRoutes(layout), door.Door.position), "found as ramp 1 by its place");

            var shutBounds = door.Door.GetComponent<Renderer>().bounds;
            door.Apply(1f);
            var openBounds = door.Door.GetComponent<Renderer>().bounds;
            Assert.AreEqual(shutBounds.max.y, openBounds.max.y, 1e-3f, "the top edge (the gauge anchor) stays");
            Assert.AreEqual(FacilityDockDoor.RolledHeight, openBounds.size.y, 1e-3f, "rolled up under the drum");
            for (var i = 1; i <= FacilityStructureModels.DoorSlats; i++)
                Assert.IsFalse(ramp.transform.Find("Slat" + i).gameObject.activeSelf, "slat " + i + " rolls away");

            door.Apply(0f);
            var again = door.Door.GetComponent<Renderer>().bounds;
            Assert.AreEqual(shutBounds.min.y, again.min.y, 1e-3f, "shut again down to the dock floor");
            for (var i = 1; i <= FacilityStructureModels.DoorSlats; i++)
                Assert.IsTrue(ramp.transform.Find("Slat" + i).gameObject.activeSelf, "slat " + i + " back");
        }

        [Test]
        public void DockDoor_WithoutATruckLoop_StaysShut()
        {
            var ramp = Make("Ramp");
            FacilityStructureModels.BuildRamp(ramp.transform, FacilityPlotLayout.DefaultCellSize, 2, 2, new FacilityBuildMaterials());
            var door = ramp.GetComponent<FacilityDockDoor>();
            door.Tick(0.5f);
            door.Tick(0.5f);
            Assert.AreEqual(0f, door.Openness);
        }

        [Test]
        public void GateBarriers_TurnTheirArmsWithTheYard()
        {
            var driverObject = Make("TruckLoop");
            var driver = driverObject.AddComponent<FacilityTruckLoopDriver>();
            var fence = Make("Fence");
            var entry = new GameObject("BarrierArm").transform;
            entry.SetParent(fence.transform, false);
            var exit = new GameObject("ExitBarrierArm").transform;
            exit.SetParent(fence.transform, false);
            var barriers = fence.AddComponent<FacilityGateBarriers>();
            barriers.Configure(driver, entry, exit, FacilityPlotLayout.DefaultCellSize);

            barriers.Tick(0f);
            Assert.AreEqual(0f, barriers.EntryOpenness, "down while no truck is near");
            Assert.Less(Quaternion.Angle(FacilityGateBarriers.ArmRotation(true, 0f), entry.rotation), 0.01f);
            Assert.Less(Quaternion.Angle(FacilityGateBarriers.ArmRotation(false, 0f), exit.rotation), 0.01f);

            // Run the yard until a truck comes in: the entry arm goes up before it reaches it.
            var up = false;
            for (var i = 0; i < 2400 && !up; i++)
            {
                driver.Tick(0.05f);
                barriers.Tick(0.05f);
                up = barriers.EntryOpenness >= 1f;
            }

            Assert.IsTrue(up, "the entry arm rises for an arriving truck");
            Assert.Less(Quaternion.Angle(FacilityGateBarriers.ArmRotation(true, 1f), entry.rotation), 0.01f);
        }
    }
}
