using LogistiCore.Facility;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The motion polish that goes with the low-poly models (12 December): the forklift's wheels, body pitch, mast and
    /// beacon; the workers' smooth corner turns and limb swing; the dock door's landing. Each can be switched off for the
    /// old-device quality setting, and none allocates per frame.
    /// </summary>
    public class FacilityModelMotionTests
    {
        const float Frame = 1f / 60f;

        // ----- Forklift -----

        static FacilityForkliftView MakeForklift(out GameObject root, out Transform model, out Transform wheel, out Transform mast, out Transform beacon)
        {
            root = new GameObject("Forklift");
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);
            model = new GameObject(FacilityModelKit.ModelPrefix + FacilityModelKit.Forklift).transform;
            model.SetParent(body, false);
            wheel = new GameObject("WheelFrontLeft").transform;
            wheel.SetParent(model, false);
            wheel.localPosition = new Vector3(-0.6f, 0.3f, -0.12f);
            mast = new GameObject("Mast").transform;
            mast.SetParent(model, false);
            beacon = new GameObject("Beacon").transform;
            beacon.SetParent(model, false);
            return root.AddComponent<FacilityForkliftView>();
        }

        [Test]
        public void Forklift_SpinsItsWheels_ByTheDistanceDriven()
        {
            var view = MakeForklift(out var root, out _, out var wheel, out _, out _);
            try
            {
                view.ApplyMotion(Vector3.zero, Frame, FacilityForkliftState.Returning, 0.5f);
                // Forwards (towards −Z) by a quarter of the wheel's circumference: a quarter turn.
                var quarter = 0.5f * Mathf.PI * 0.3f;
                view.ApplyMotion(new Vector3(0f, 0f, -quarter), Frame, FacilityForkliftState.Returning, 0.5f);
                Assert.AreEqual(90f, Quaternion.Angle(Quaternion.identity, wheel.localRotation), 0.1f);
                Assert.Greater(view.Speed, 0f, "driving forwards");

                view.ApplyMotion(Vector3.zero, Frame, FacilityForkliftState.Returning, 0.5f);
                Assert.AreEqual(0f, Quaternion.Angle(Quaternion.identity, wheel.localRotation), 0.1f, "reversing turns them back");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Forklift_PitchesWithinItsLimit_TiltsTheMastWithTheLoad_AndFlashesTheBeaconWhileDriving()
        {
            var view = MakeForklift(out var root, out var model, out _, out var mast, out var beacon);
            try
            {
                var position = Vector3.zero;
                view.ApplyMotion(position, Frame, FacilityForkliftState.ToTruck, 0.5f);
                var flashed = false;
                for (var i = 0; i < 60; i++)
                {
                    position.z -= 0.05f;
                    view.ApplyMotion(position, Frame, FacilityForkliftState.ToTruck, 0.5f);
                    Assert.LessOrEqual(Mathf.Abs(view.PitchDegrees), FacilityForkliftView.MaxPitchDegrees + 1e-4f);
                    flashed |= beacon.localScale != Vector3.one;
                }

                Assert.IsTrue(flashed, "the beacon flashes while driving");
                Assert.AreEqual(FacilityForklift.CarryTiltDegrees, Quaternion.Angle(Quaternion.identity, mast.localRotation), 0.01f, "the mast leans back with the load");
                Assert.Greater(Quaternion.Angle(Quaternion.identity, model.localRotation), 0f, "the body pitched pulling away");

                // Standing still: the beacon rests.
                for (var i = 0; i < 120; i++)
                    view.ApplyMotion(position, Frame, FacilityForkliftState.Picking, 0f);
                Assert.AreEqual(Vector3.one, beacon.localScale);
                Assert.AreEqual(0f, Quaternion.Angle(Quaternion.identity, mast.localRotation), 0.01f, "level with no load");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Forklift_WithoutDetailMotion_KeepsItsPartsAtRest()
        {
            var view = MakeForklift(out var root, out var model, out _, out var mast, out var beacon);
            try
            {
                view.DetailMotion = false;
                var position = Vector3.zero;
                for (var i = 0; i < 60; i++)
                {
                    position.z -= 0.05f;
                    view.ApplyMotion(position, Frame, FacilityForkliftState.ToTruck, 0.5f);
                }

                Assert.AreEqual(Quaternion.identity, model.localRotation);
                Assert.AreEqual(Quaternion.identity, mast.localRotation);
                Assert.AreEqual(Vector3.one, beacon.localScale);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Forklift_WithThePrimitiveBody_DoesNothingExtra()
        {
            var root = new GameObject("Forklift");
            try
            {
                var body = new GameObject("Body").transform;
                body.SetParent(root.transform, false);
                var block = new GameObject("Body").transform;
                block.SetParent(body, false);
                var view = root.AddComponent<FacilityForkliftView>();
                for (var i = 0; i < 10; i++)
                    view.ApplyMotion(new Vector3(0f, 0f, -0.1f * i), Frame, FacilityForkliftState.ToTruck, 0.5f);
                Assert.AreEqual(Quaternion.identity, block.localRotation, "the primitive blocks are never pitched one by one");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Forklift_Motion_DoesNotAllocate()
        {
            var view = MakeForklift(out var root, out _, out _, out _, out _);
            try
            {
                view.ApplyMotion(Vector3.zero, Frame, FacilityForkliftState.ToTruck, 0f);
                Assert.That(() =>
                {
                    for (var i = 0; i < 100; i++)
                        view.ApplyMotion(new Vector3(0f, 0f, -0.04f * i), Frame, FacilityForkliftState.ToTruck, i / 100f);
                }, Is.Not.AllocatingGCMemory());
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // ----- Workers -----

        [Test]
        public void WorkerLoop_TurnsSmoothlyThroughACorner()
        {
            var loop = new FacilityWorkerLoop(new[] { new Vector2(0f, 0f), new Vector2(10f, 0f), new Vector2(10f, 10f), new Vector2(0f, 10f) });
            var straight = loop.TurningHeading(5f, FacilityWorkers.TurnDistance);
            Assert.AreEqual(0f, Vector2.Angle(Vector2.right, straight), 0.01f, "straight on a side");

            var corner = loop.TurningHeading(10f, FacilityWorkers.TurnDistance);
            Assert.AreEqual(45f, Vector2.Angle(Vector2.right, corner), 0.5f, "halfway round at the corner");

            var previous = loop.TurningHeading(10f - FacilityWorkers.TurnDistance * 1.5f, FacilityWorkers.TurnDistance);
            for (var d = 10f - FacilityWorkers.TurnDistance * 1.5f; d <= 10f + FacilityWorkers.TurnDistance * 1.5f; d += 0.05f)
            {
                var heading = loop.TurningHeading(d, FacilityWorkers.TurnDistance);
                Assert.Less(Vector2.Angle(previous, heading), 46f, "no snap");
                previous = heading;
            }
        }

        [Test]
        public void Workers_SwingTheirLimbsAboutTheirTops_AndRestWithoutDetailMotion()
        {
            var root = new GameObject("Workers");
            var worker = new GameObject("Worker0").transform;
            worker.SetParent(root.transform, false);
            var body = new GameObject("Body").transform;
            body.SetParent(worker, false);
            var leg = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            leg.name = "LegLeft";
            leg.SetParent(body, false);
            leg.localPosition = new Vector3(-0.09f, 0.45f, 0f);
            leg.localScale = new Vector3(0.15f, 0.9f, 0.2f);
            try
            {
                var workers = root.AddComponent<FacilityWorkers>();
                var settings = new SerializedObject(workers);
                settings.FindProperty("workers").arraySize = 1;
                settings.FindProperty("workers").GetArrayElementAtIndex(0).objectReferenceValue = worker;
                settings.FindProperty("bodies").arraySize = 1;
                settings.FindProperty("bodies").GetArrayElementAtIndex(0).objectReferenceValue = body;
                settings.ApplyModifiedPropertiesWithoutUndo();

                var hip = leg.localPosition + new Vector3(0f, 0.45f, 0f);
                // A quarter of a stride: the swing is at its widest.
                var seconds = 0.5f / FacilityWorkers.StepsPerSecond;
                workers.Place(seconds, true);
                Assert.AreEqual(FacilityWorkers.LimbSwingDegrees, Quaternion.Angle(Quaternion.identity, leg.localRotation), 0.5f);
                var top = leg.localPosition + leg.localRotation * new Vector3(0f, 0.45f, 0f);
                Assert.AreEqual(0f, Vector3.Distance(hip, top), 1e-3f, "the hip stays put");

                workers.Place(seconds, false);
                Assert.AreEqual(Quaternion.identity, leg.localRotation, "placed by the scene setup: at rest");

                workers.DetailMotion = false;
                workers.Place(seconds, true);
                Assert.AreEqual(Quaternion.identity, leg.localRotation, "no swing on the old-device setting");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LimbSwing_IsInStepWithTheSway()
        {
            for (var t = 0f; t < 2f; t += 0.07f)
            {
                Assert.AreEqual(Mathf.Sign(FacilityWorkers.Sway(t)), Mathf.Sign(FacilityWorkers.LimbSwing(t)));
                Assert.LessOrEqual(Mathf.Abs(FacilityWorkers.LimbSwing(t)), FacilityWorkers.LimbSwingDegrees + 1e-4f);
            }
        }

        // ----- Dock door -----

        [Test]
        public void DockDoor_ReboundsALittle_JustAfterItLands()
        {
            Assert.AreEqual(0f, FacilityDockDoor.LandingBounce(-0.1f));
            Assert.AreEqual(0f, FacilityDockDoor.LandingBounce(0f), 1e-6f);
            Assert.AreEqual(0f, FacilityDockDoor.LandingBounce(FacilityDockDoor.LandingSeconds));
            var peak = FacilityDockDoor.LandingBounce(FacilityDockDoor.LandingSeconds * 0.5f);
            Assert.Greater(peak, 0f);
            var rebound = FacilityDockDoor.DoorBlockHeight(0f) - FacilityDockDoor.DoorBlockHeight(peak);
            Assert.AreEqual(FacilityDockDoor.LandingRebound, rebound, 1e-3f, "metres up off the dock");
        }
    }
}
