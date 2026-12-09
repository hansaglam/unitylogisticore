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
    /// Day 8 animation polish, all visual and allocation-free: the truck's wheels, steering, braking dip and lean (its root
    /// stays exactly on the yard's pose, so the traffic rules are untouched), the forklift's eased lift and mast tilt, the
    /// dock door's timing synced with docking (up just before the truck stands there, down after it leaves, eased), the
    /// workers' sway, and the conveyor's belt that runs while its door is up.
    /// </summary>
    public class FacilityMotionPolishTests
    {
        const float Step = 0.05f;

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

        /// <summary>A truck of empty parts: a cab with a front and a drive wheel, a trailer with a rear wheel.</summary>
        FacilityTruckView MakeTruck()
        {
            var root = Make("Truck");
            var cab = new GameObject("Cab").transform;
            cab.SetParent(root.transform, false);
            cab.localPosition = FacilityModelKit.CabOffset;
            var trailer = new GameObject("Trailer").transform;
            trailer.SetParent(root.transform, false);
            new GameObject("WheelFrontLeft").transform.SetParent(cab, false);
            new GameObject("WheelDriveLeft").transform.SetParent(cab, false);
            new GameObject("WheelRearLeft").transform.SetParent(trailer, false);
            var view = root.AddComponent<FacilityTruckView>();
            var settings = new SerializedObject(view);
            settings.FindProperty("cab").objectReferenceValue = cab;
            settings.FindProperty("trailer").objectReferenceValue = trailer;
            settings.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        // ----- Truck -----

        [Test]
        public void Truck_RootStaysOnTheYardPose_WhileWheelsSpinAndTheCabDipsUnderBraking()
        {
            var truck = MakeTruck();
            Assert.AreEqual(3, truck.WheelCount, "wheels found by name");
            var front = truck.Cab.Find("WheelFrontLeft");
            var drive = truck.Cab.Find("WheelDriveLeft");

            // Heading south along world −Z (the model's front is local −Z, so the root is unturned).
            var rotation = Quaternion.identity;
            var z = 0f;
            var speed = 0f;
            truck.Drive(Vector3.zero, rotation, 0f, snap: true);
            var maxPitch = 0f;
            for (var i = 0; i < 40; i++)
            {
                speed += 0.5f;
                z -= speed * Step;
                var position = new Vector3(0f, 0f, z);
                truck.Drive(position, rotation, Step, snap: false);
                Assert.AreEqual(position, truck.transform.position, "the root is the yard's pose: footprints unchanged");
                Assert.AreEqual(rotation, truck.transform.rotation);
                maxPitch = Mathf.Max(maxPitch, truck.PitchDegrees);
            }

            Assert.Greater(truck.Speed, 5f, "forward speed along the cab's heading");
            Assert.Greater(maxPitch, 0.2f, "the nose lifts as it pulls away");
            Assert.AreNotEqual(Quaternion.identity, drive.localRotation, "the wheels turn");

            var minPitch = 0f;
            for (var i = 0; i < 40 && speed > 0f; i++)
            {
                speed = Mathf.Max(0f, speed - 0.5f);
                z -= speed * Step;
                truck.Drive(new Vector3(0f, 0f, z), rotation, Step, snap: false);
                minPitch = Mathf.Min(minPitch, truck.PitchDegrees);
            }

            Assert.Less(minPitch, -0.2f, "the nose dips under braking");
            Assert.LessOrEqual(Mathf.Abs(minPitch), FacilityTruckView.MaxPitchDegrees + 1e-4f);
            Assert.AreEqual(0f, truck.SteerDegrees, 1e-3f, "no steering on a straight");
            Assert.AreEqual(Quaternion.Angle(drive.localRotation, Quaternion.identity), Quaternion.Angle(front.localRotation, Quaternion.identity), 1e-2f, "front wheels spin alike when straight");

            truck.Drive(new Vector3(30f, 0f, 30f), rotation, Step, snap: true);
            Assert.AreEqual(0f, truck.Speed, "a pool truck reappearing starts at rest");
            Assert.AreEqual(0f, truck.PitchDegrees);
        }

        [Test]
        public void Truck_SteersIntoACurve_AndLeansOutOfIt()
        {
            var truck = MakeTruck();
            var radius = 10f;
            var speed = 6f;
            var yawRate = speed / radius * Mathf.Rad2Deg;
            var heading = 0f;
            var position = Vector3.zero;
            truck.Drive(position, Quaternion.Euler(0f, heading, 0f), 0f, snap: true);
            for (var i = 0; i < 60; i++)
            {
                heading += yawRate * Step;
                var rotation = Quaternion.Euler(0f, heading, 0f);
                position += rotation * Vector3.back * (speed * Step);
                truck.Drive(position, rotation, Step, snap: false);
            }

            var expected = FacilityTruckView.SteerFor(speed, yawRate);
            Assert.Greater(truck.SteerDegrees, 5f, "a clockwise turn steers right");
            Assert.AreEqual(expected, truck.SteerDegrees, 1.5f);
            Assert.Less(truck.RollDegrees, 0f, "leans out of the turn");
            Assert.GreaterOrEqual(truck.RollDegrees, -FacilityTruckView.MaxRollDegrees - 1e-4f);
        }

        [Test]
        public void Truck_PolishFormulas_AreBoundedAndSigned()
        {
            Assert.AreEqual(0f, FacilityTruckView.SteerFor(0f, 30f), "standing: no steering from a turn rate");
            Assert.Greater(FacilityTruckView.SteerFor(5f, 20f), 0f);
            Assert.Less(FacilityTruckView.SteerFor(-3f, 20f), 0f, "reversing flips the wheel angle");
            Assert.AreEqual(FacilityTruckView.MaxSteerDegrees, FacilityTruckView.SteerFor(0.5f, 500f), 1e-4f);
            Assert.AreEqual(FacilityTruckView.MaxPitchDegrees, FacilityTruckView.PitchFor(100f), 1e-4f);
            Assert.AreEqual(-FacilityTruckView.MaxPitchDegrees, FacilityTruckView.PitchFor(-100f), 1e-4f);
            Assert.AreEqual(0f, FacilityTruckView.RollFor(0f, 40f));
            Assert.AreEqual(-FacilityTruckView.MaxRollDegrees, FacilityTruckView.RollFor(9f, 300f), 1e-4f);
        }

        // ----- Forklift -----

        [Test]
        public void Forklift_LiftIsEasedAndContinuous_ThePalletLeavesTheForksInTheTrailer()
        {
            void Motion(FacilityForkliftState state, float t, out float lift, out float tilt, out bool shown)
            {
                FacilityForklift.ForkMotion(state, t, out lift, out tilt, out shown);
            }

            Motion(FacilityForkliftState.Picking, 0.2f, out var lift, out var tilt, out var shown);
            Assert.AreEqual(0f, lift, "the forks wait low under the pallet first");
            Assert.IsTrue(shown);
            Motion(FacilityForkliftState.Picking, 1f, out var picked, out var pickedTilt, out _);
            Motion(FacilityForkliftState.ToTruck, 0f, out var carried, out var carriedTilt, out shown);
            Assert.AreEqual(picked, carried, 1e-5f, "picking ends where carrying starts");
            Assert.AreEqual(pickedTilt, carriedTilt, 1e-5f);
            Assert.AreEqual(FacilityForklift.CarryTiltDegrees, carriedTilt, "tilted back while carrying");
            Assert.IsTrue(shown);

            Motion(FacilityForkliftState.Dropping, 0f, out var dropStart, out var dropTilt, out shown);
            Assert.AreEqual(carried, dropStart, 1e-5f);
            Assert.AreEqual(carriedTilt, dropTilt, 1e-5f);
            Assert.IsTrue(shown);
            Motion(FacilityForkliftState.Dropping, 0.5f, out var half, out _, out _);
            Assert.That(half, NUnit.Framework.Is.InRange(0.01f, 0.99f), "lowering");
            Motion(FacilityForkliftState.Dropping, 0.9f, out var low, out var lowTilt, out shown);
            Assert.AreEqual(0f, low, 1e-5f);
            Assert.AreEqual(0f, lowTilt, 1e-5f, "level when set down");
            Assert.IsFalse(shown, "the pallet stays in the trailer");
            Motion(FacilityForkliftState.Returning, 0f, out var back, out _, out shown);
            Assert.AreEqual(low, back, 1e-5f);
            Assert.IsFalse(shown);

            // Eased: slow at the start and the end of a lift.
            Motion(FacilityForkliftState.Picking, 0.33f, out var early, out _, out _);
            Motion(FacilityForkliftState.Picking, 0.6f, out var middle, out _, out _);
            Assert.Less(early, 0.05f);
            Assert.AreEqual(0.5f, middle, 1e-4f);
        }

        [Test]
        public void ForkliftView_TiltsTheForks_AndShowsThePalletOnlyWhileOnThem()
        {
            var root = Make("Forklift");
            var forks = new GameObject("Forks").transform;
            forks.SetParent(root.transform, false);
            var pallet = new GameObject("Pallet");
            pallet.transform.SetParent(forks, false);
            pallet.SetActive(false);
            var view = root.AddComponent<FacilityForkliftView>();
            var settings = new SerializedObject(view);
            settings.FindProperty("forks").objectReferenceValue = forks;
            settings.FindProperty("pallet").objectReferenceValue = pallet;
            settings.ApplyModifiedPropertiesWithoutUndo();

            view.ApplyForks(FacilityForkliftState.ToTruck, 0.5f);
            Assert.IsTrue(pallet.activeSelf);
            Assert.AreEqual(FacilityForkliftView.DefaultForkRaised, forks.localPosition.y, 1e-5f);
            Assert.AreEqual(FacilityForklift.CarryTiltDegrees, Quaternion.Angle(Quaternion.identity, forks.localRotation), 1e-3f);
            view.ApplyForks(FacilityForkliftState.Dropping, 0.95f);
            Assert.IsFalse(pallet.activeSelf);
            Assert.AreEqual(FacilityForkliftView.DefaultForkLowered, forks.localPosition.y, 1e-5f);
            Assert.AreEqual(0f, Quaternion.Angle(Quaternion.identity, forks.localRotation), 1e-3f);
        }

        // ----- Dock door -----

        [Test]
        public void DockDoor_IsUpJustBeforeTheTruckStands_AndWaitsForItToLeave()
        {
            Assert.Greater(FacilityDockDoor.OpenLeadSeconds, FacilityDockDoor.RollSeconds);
            Assert.LessOrEqual(FacilityDockDoor.OpenLeadSeconds, FacilityDockDoor.RollSeconds + 1f, "synced: not standing open long before the truck");

            // Rolling from the lead: fully up OpenMarginSeconds before the truck stands at the ramp.
            var openness = 0f;
            var steps = Mathf.RoundToInt((FacilityDockDoor.OpenLeadSeconds - FacilityDockDoor.OpenMarginSeconds) / Step);
            for (var i = 0; i < steps; i++)
            {
                var toDock = FacilityDockDoor.OpenLeadSeconds - i * Step;
                openness = FacilityDockDoor.Step(openness, FacilityDockDoor.WantsOpen(FacilityDockState.Arriving, toDock, FacilityForkliftState.Idle), Step);
            }

            Assert.GreaterOrEqual(openness, 1f - 1e-4f);

            var hold = 0f;
            Assert.IsTrue(FacilityDockDoor.HoldOpen(true, ref hold, Step));
            Assert.AreEqual(FacilityDockDoor.CloseDelaySeconds, hold);
            var heldFor = 0f;
            while (FacilityDockDoor.HoldOpen(false, ref hold, Step))
                heldFor += Step;
            Assert.AreEqual(FacilityDockDoor.CloseDelaySeconds, heldFor, Step + 1e-4f, "stays up behind the leaving trailer");
            Assert.IsFalse(FacilityDockDoor.HoldOpen(false, ref hold, Step));
        }

        [Test]
        public void DockDoor_EasesAtTheStops()
        {
            Assert.AreEqual(0f, FacilityDockDoor.DisplayOpenness(0f));
            Assert.AreEqual(1f, FacilityDockDoor.DisplayOpenness(1f));
            Assert.AreEqual(0.5f, FacilityDockDoor.DisplayOpenness(0.5f), 1e-5f);
            Assert.Less(FacilityDockDoor.DisplayOpenness(0.1f), 0.1f, "starts slowly");
            Assert.Greater(FacilityDockDoor.DisplayOpenness(0.9f), 0.9f, "stops softly");
            var last = 0f;
            for (var t = 0f; t <= 1f; t += 0.05f)
            {
                var shown = FacilityDockDoor.DisplayOpenness(t);
                Assert.GreaterOrEqual(shown, last);
                last = shown;
            }
        }

        [Test]
        public void DockDoors_WithTheCloseDelay_AreStillUpForEveryDockedTruckAndForklift_AndCloseAgain()
        {
            var yard = new FacilityTruckYard(FacilityLoopTimings.Default, new FakeFacilityContract(), 3);
            var openness = new float[3];
            var hold = new float[3];
            var closedAfter = new bool[3];
            var opened = new bool[3];
            for (var tick = 0; tick < 8000; tick++)
            {
                for (var r = 0; r < 3; r++)
                {
                    var open = FacilityDockDoor.HoldOpen(FacilityDockDoor.WantsOpen(yard, r), ref hold[r], Step);
                    openness[r] = FacilityDockDoor.Step(openness[r], open, Step);
                }

                yard.Step(Step);
                for (var r = 0; r < 3; r++)
                {
                    var forklift = yard.RampForklift(r).State;
                    if (forklift == FacilityForkliftState.ToTruck || forklift == FacilityForkliftState.Dropping || forklift == FacilityForkliftState.Returning)
                        Assert.GreaterOrEqual(openness[r], 1f, "ramp " + r + " door up for the forklift");
                    if (yard.RampState(r) == FacilityDockState.Docked)
                        Assert.GreaterOrEqual(openness[r], 1f, "ramp " + r + " door up at the docked truck");
                    if (openness[r] >= 1f)
                        opened[r] = true;
                    else if (opened[r] && openness[r] <= 0f)
                        closedAfter[r] = true;
                }
            }

            for (var r = 0; r < 3; r++)
            {
                Assert.IsTrue(opened[r], "ramp " + r + " opens");
                Assert.IsTrue(closedAfter[r], "ramp " + r + " closes again");
            }
        }

        // ----- Workers -----

        [Test]
        public void Workers_SwayOntoEachFoot_InStepWithTheBob()
        {
            for (var t = 0f; t < 2f; t += 0.01f)
                Assert.That(Mathf.Abs(FacilityWorkers.Sway(t)), NUnit.Framework.Is.LessThanOrEqualTo(FacilityWorkers.SwayDegrees + 1e-4f));
            var step = 0.5f / FacilityWorkers.StepsPerSecond;
            Assert.AreEqual(0f, FacilityWorkers.Bob(0f), 1e-5f);
            Assert.AreEqual(0f, FacilityWorkers.Sway(0f), 1e-5f, "upright between steps");
            Assert.AreEqual(FacilityWorkers.BobHeight, FacilityWorkers.Bob(step), 1e-5f);
            Assert.AreEqual(FacilityWorkers.SwayDegrees, Mathf.Abs(FacilityWorkers.Sway(step)), 1e-4f, "fully on one foot at the top of a step");
            Assert.AreEqual(-FacilityWorkers.Sway(step), FacilityWorkers.Sway(step * 3f), 1e-4f, "then on the other foot");
        }

        // ----- Conveyor -----

        FacilityConveyor MakeRampConveyor(out FacilityDockDoor door)
        {
            var ramp = Make("Ramp");
            FacilityStructureModels.BuildRamp(ramp.transform, FacilityPlotLayout.DefaultCellSize, 2, 2, new FacilityBuildMaterials());
            door = ramp.GetComponent<FacilityDockDoor>();
            return ramp.transform.Find(FacilityStructureModels.ConveyorName).GetComponent<FacilityConveyor>();
        }

        [Test]
        public void Conveyor_RunsWhileTheDoorIsUp_AndSpinsDownWhenItShuts()
        {
            var conveyor = MakeRampConveyor(out var door);
            conveyor.Bind();
            Assert.AreEqual(1, conveyor.BeltCount);
            Assert.AreEqual(2, conveyor.RollerCount);
            Assert.AreEqual(2, conveyor.CartonCount);

            conveyor.Tick(1f / 30f);
            Assert.AreEqual(0f, conveyor.Speed, "stands while the door is shut");

            door.SetOpenness(1f);
            var carton = conveyor.transform.Find("Carton0");
            var roller = conveyor.transform.Find("Roller0");
            var cartonZ = carton.localPosition.z;
            var rollerRest = roller.localRotation;
            for (var i = 0; i < 20; i++)
                conveyor.Tick(Step);
            Assert.AreEqual(FacilityConveyor.BeltSpeed, conveyor.Speed, 1e-4f, "full speed after spinning up");
            Assert.AreNotEqual(cartonZ, carton.localPosition.z, "the cartons ride the belt");
            Assert.Greater(Quaternion.Angle(rollerRest, roller.localRotation), 0.1f, "the rollers turn");

            var block = new MaterialPropertyBlock();
            conveyor.transform.Find("Belt").GetComponent<Renderer>().GetPropertyBlock(block);
            Assert.AreNotEqual(0f, block.GetVector("_BaseMap_ST").w, "the belt texture scrolls through the property block");

            door.SetOpenness(0f);
            for (var i = 0; i < 20; i++)
                conveyor.Tick(Step);
            Assert.AreEqual(0f, conveyor.Speed, "spun down");
        }

        [Test]
        public void Conveyor_Formulas()
        {
            Assert.AreEqual(FacilityConveyor.BeltSpeed, FacilityConveyor.StepSpeed(0f, true, FacilityConveyor.SpinUpSeconds), 1e-5f);
            Assert.AreEqual(0f, FacilityConveyor.StepSpeed(FacilityConveyor.BeltSpeed, false, FacilityConveyor.SpinUpSeconds), 1e-5f);
            Assert.AreEqual(FacilityConveyor.BeltSpeed, FacilityConveyor.StepSpeed(FacilityConveyor.BeltSpeed, true, 5f), "capped");
            Assert.AreEqual(0f, FacilityConveyor.TextureOffset(0f));
            Assert.AreEqual(0f, FacilityConveyor.TextureOffset(FacilityConveyor.TileMeters), 1e-5f, "one tile later the pattern repeats");
            Assert.AreEqual(0.75f, FacilityConveyor.TextureOffset(FacilityConveyor.TileMeters * 0.25f), 1e-5f, "stripes move towards +Z (the building)");
            Assert.IsFalse(FacilityConveyor.Runs(0.2f));
            Assert.IsTrue(FacilityConveyor.Runs(1f));
        }

        // ----- Allocation counters -----

        [Test]
        public void PerFrameAnimation_DoesNotAllocate()
        {
            var truck = MakeTruck();
            var conveyor = MakeRampConveyor(out var door);
            door.Bind(null, 0);
            door.SetOpenness(1f);
            var forkliftRoot = Make("Forklift");
            var forks = new GameObject("Forks").transform;
            forks.SetParent(forkliftRoot.transform, false);
            var forklift = forkliftRoot.AddComponent<FacilityForkliftView>();
            var settings = new SerializedObject(forklift);
            settings.FindProperty("forks").objectReferenceValue = forks;
            settings.ApplyModifiedPropertiesWithoutUndo();

            var workersRoot = Make("Workers");
            var walker = new GameObject("Worker 1").transform;
            walker.SetParent(workersRoot.transform, false);
            var body = new GameObject("Body").transform;
            body.SetParent(walker, false);
            var workers = workersRoot.AddComponent<FacilityWorkers>();
            var workerSettings = new SerializedObject(workers);
            workerSettings.FindProperty("workers").arraySize = 1;
            workerSettings.FindProperty("workers").GetArrayElementAtIndex(0).objectReferenceValue = walker;
            workerSettings.FindProperty("bodies").arraySize = 1;
            workerSettings.FindProperty("bodies").GetArrayElementAtIndex(0).objectReferenceValue = body;
            workerSettings.ApplyModifiedPropertiesWithoutUndo();

            // Warm up: bind parts, create property blocks, fill caches.
            var z = 0f;
            truck.Drive(Vector3.zero, Quaternion.identity, 0f, true);
            for (var i = 0; i < 5; i++)
            {
                z -= 0.2f;
                truck.Drive(new Vector3(0f, 0f, z), Quaternion.Euler(0f, i, 0f), Step, false);
                conveyor.Tick(Step);
                door.Tick(Step);
                forklift.ApplyForks(FacilityForkliftState.Dropping, i * 0.2f);
                workers.Tick(Step);
            }

            Assert.That(() =>
            {
                for (var i = 0; i < 50; i++)
                {
                    z -= 0.2f;
                    truck.Drive(new Vector3(0f, 0f, z), Quaternion.Euler(0f, i * 0.5f, 0f), Step, false);
                    conveyor.Tick(Step);
                    door.Tick(Step);
                    forklift.ApplyForks(i % 2 == 0 ? FacilityForkliftState.Picking : FacilityForkliftState.Dropping, (i % 10) * 0.1f);
                    workers.Tick(Step);
                }
            }, Is.Not.AllocatingGCMemory());
        }
    }
}
