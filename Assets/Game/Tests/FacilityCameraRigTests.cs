using LogistiCore.Facility;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    public class FacilityCameraRigTests
    {
        const float Epsilon = 0.0005f;

        static void AssertNear(Vector2 expected, Vector2 actual)
        {
            Assert.AreEqual(expected.x, actual.x, Epsilon, "x");
            Assert.AreEqual(expected.y, actual.y, Epsilon, "y");
        }

        [Test]
        public void ClampFocus_KeepsTheFocusInsideTheBounds()
        {
            var min = new Vector2(-24f, -16f);
            var max = new Vector2(24f, 16f);

            AssertNear(new Vector2(3f, -4f), FacilityCameraRig.ClampFocus(new Vector2(3f, -4f), min, max));
            AssertNear(new Vector2(24f, -16f), FacilityCameraRig.ClampFocus(new Vector2(90f, -40f), min, max));
            AssertNear(new Vector2(-24f, 16f), FacilityCameraRig.ClampFocus(new Vector2(-25f, 16.5f), min, max));
            AssertNear(new Vector2(0f, 1f), FacilityCameraRig.ClampFocus(new Vector2(7f, 9f), new Vector2(2f, 3f), new Vector2(-2f, -1f)));
        }

        [Test]
        public void ClampSize_StaysBetweenTheLimits()
        {
            Assert.AreEqual(7f, FacilityCameraRig.ClampSize(2f, 7f, 24f), Epsilon);
            Assert.AreEqual(24f, FacilityCameraRig.ClampSize(40f, 7f, 24f), Epsilon);
            Assert.AreEqual(12f, FacilityCameraRig.ClampSize(12f, 7f, 24f), Epsilon);
            Assert.AreEqual(7f, FacilityCameraRig.ClampSize(12f, 7f, 3f), Epsilon);
            Assert.Greater(FacilityCameraRig.ClampSize(-5f, 0f, 0f), 0f);
        }

        [Test]
        public void GroundOffset_TopDownMatchesUnitsPerPixel()
        {
            // Looking straight down with no yaw, screen right is +X and screen up is +Z.
            var offset = FacilityCameraRig.GroundOffset(new Vector2(100f, 50f), 10f, 1000f, 90f, 0f);

            AssertNear(new Vector2(2f, 1f), offset);
        }

        [Test]
        public void GroundOffset_FollowsTheIsometricCameraAxes()
        {
            const float pitch = 30f;
            const float yaw = 45f;
            var rotation = Quaternion.Euler(pitch, yaw, 0f);
            var right = rotation * Vector3.right;
            var forward = rotation * Vector3.forward;
            var flatForward = new Vector3(forward.x, 0f, forward.z).normalized;

            var sideways = FacilityCameraRig.GroundOffset(new Vector2(500f, 0f), 10f, 1000f, pitch, yaw);
            AssertNear(new Vector2(right.x, right.z) * 10f, sideways);

            // Screen up stretches by 1 / sin(pitch) on the ground: 10 units of view height -> 20 m at 30 degrees.
            var upward = FacilityCameraRig.GroundOffset(new Vector2(0f, 500f), 10f, 1000f, pitch, yaw);
            AssertNear(new Vector2(flatForward.x, flatForward.z) * 20f, upward);
        }

        [Test]
        public void GroundOffset_AgreesWithTheCameraProjection()
        {
            const float pitch = 30f;
            const float yaw = 45f;
            const float size = 12f;
            const float screenHeight = 1080f;
            var rotation = Quaternion.Euler(pitch, yaw, 0f);
            var focus = new Vector3(3f, 0f, -2f);
            var screenOffset = new Vector2(-140f, 260f);

            // A point on the orthographic image plane through the focus, then along the view ray to y = 0.
            var unitsPerPixel = size * 2f / screenHeight;
            var onPlane = focus + rotation * new Vector3(screenOffset.x * unitsPerPixel, screenOffset.y * unitsPerPixel, 0f);
            var view = rotation * Vector3.forward;
            var t = -onPlane.y / view.y;
            var hit = onPlane + view * t;

            var offset = FacilityCameraRig.GroundOffset(screenOffset, size, screenHeight, pitch, yaw);
            AssertNear(new Vector2(hit.x - focus.x, hit.z - focus.z), offset);
        }

        [Test]
        public void ZoomAbout_KeepsTheGroundUnderTheFingerStill()
        {
            var min = new Vector2(-100f, -100f);
            var max = new Vector2(100f, 100f);
            var focus = new Vector2(2f, -1f);
            var screenOffset = new Vector2(300f, -120f);

            FacilityCameraRig.ZoomAbout(focus, 16f, screenOffset, 1.6f, 1080f, 30f, 45f, 7f, 24f, min, max, out var newFocus, out var newSize);

            Assert.AreEqual(10f, newSize, Epsilon);
            var before = focus + FacilityCameraRig.GroundOffset(screenOffset, 16f, 1080f, 30f, 45f);
            var after = newFocus + FacilityCameraRig.GroundOffset(screenOffset, newSize, 1080f, 30f, 45f);
            AssertNear(before, after);
        }

        [Test]
        public void ZoomAbout_ClampsSizeAndFocus()
        {
            var min = new Vector2(-24f, -16f);
            var max = new Vector2(24f, 16f);

            FacilityCameraRig.ZoomAbout(Vector2.zero, 16f, Vector2.zero, 100f, 1080f, 30f, 45f, 7f, 24f, min, max, out var focus, out var size);
            Assert.AreEqual(7f, size, Epsilon);
            AssertNear(Vector2.zero, focus);

            FacilityCameraRig.ZoomAbout(Vector2.zero, 16f, Vector2.zero, 0.01f, 1080f, 30f, 45f, 7f, 24f, min, max, out focus, out size);
            Assert.AreEqual(24f, size, Epsilon);

            FacilityCameraRig.ZoomAbout(new Vector2(23f, 15f), 16f, new Vector2(900f, 500f), 4f, 1080f, 30f, 45f, 7f, 24f, min, max, out focus, out size);
            Assert.LessOrEqual(focus.x, max.x + Epsilon);
            Assert.LessOrEqual(focus.y, max.y + Epsilon);
        }

        [Test]
        public void CameraPosition_LooksAtTheFocusFromTheFixedAngle()
        {
            var focus = new Vector2(5f, -3f);
            var position = FacilityCameraRig.CameraPosition(focus, 0.5f, 80f, 30f, 45f);
            var forward = Quaternion.Euler(30f, 45f, 0f) * Vector3.forward;
            var target = position + forward * 80f;

            Assert.AreEqual(5f, target.x, Epsilon);
            Assert.AreEqual(0.5f, target.y, Epsilon);
            Assert.AreEqual(-3f, target.z, Epsilon);
            Assert.AreEqual(80f * Mathf.Sin(30f * Mathf.Deg2Rad) + 0.5f, position.y, Epsilon);
        }

        [Test]
        public void Rig_PansWithinBoundsWithoutInput()
        {
            var cameraObject = new GameObject("FacilityRigTest", typeof(Camera));
            try
            {
                var rig = cameraObject.AddComponent<FacilityCameraRig>();
                rig.ResetView();
                var camera = cameraObject.GetComponent<Camera>();
                Assert.IsTrue(camera.orthographic);
                Assert.AreEqual(rig.OrthographicSize, camera.orthographicSize, Epsilon);
                var euler = cameraObject.transform.rotation.eulerAngles;
                Assert.AreEqual(FacilityCameraRig.DefaultPitch, euler.x, 0.01f);
                Assert.AreEqual(FacilityCameraRig.DefaultYaw, euler.y, 0.01f);

                rig.PanScreenDelta(new Vector2(-100000f, -100000f));
                Assert.LessOrEqual(rig.Focus.x, rig.BoundsMax.x + Epsilon);
                Assert.GreaterOrEqual(rig.Focus.x, rig.BoundsMin.x - Epsilon);
                Assert.LessOrEqual(rig.Focus.y, rig.BoundsMax.y + Epsilon);
                Assert.GreaterOrEqual(rig.Focus.y, rig.BoundsMin.y - Epsilon);

                rig.FocusOn(new Vector3(1000f, 0f, -1000f));
                AssertNear(new Vector2(rig.BoundsMax.x, rig.BoundsMin.y), rig.Focus);
            }
            finally
            {
                Object.DestroyImmediate(cameraObject);
            }
        }
    }
}
