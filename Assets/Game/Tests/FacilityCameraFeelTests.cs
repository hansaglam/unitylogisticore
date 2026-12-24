using LogistiCore.Facility;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The facility camera's feel (12 December): eased wheel and pinch zoom, pan and zoom inertia that slows to a stop
    /// inside the bounds, the opening glide onto the start framing, no allocation per step. The bounds and framing
    /// themselves stay covered by <see cref="FacilityCameraRigTests"/>.
    /// </summary>
    public class FacilityCameraFeelTests
    {
        const float Frame = 1f / 60f;

        GameObject _object;
        FacilityCameraRig _rig;

        [SetUp]
        public void SetUp()
        {
            _object = new GameObject("FacilityCameraFeel", typeof(Camera));
            _rig = _object.AddComponent<FacilityCameraRig>();
            _rig.ConfigureFeel(FacilityCameraRig.DefaultWheelSmoothing, FacilityCameraRig.DefaultPinchSmoothing, FacilityCameraRig.DefaultInertiaDamping, FacilityCameraRig.DefaultIntroSeconds);
            _rig.ResetView();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_object);
        }

        void Run(float seconds)
        {
            var steps = Mathf.CeilToInt(seconds / Frame);
            for (var i = 0; i < steps; i++)
                _rig.Step(Frame);
        }

        void AssertInsideBounds()
        {
            Assert.LessOrEqual(_rig.Focus.x, _rig.BoundsMax.x + 1e-4f);
            Assert.GreaterOrEqual(_rig.Focus.x, _rig.BoundsMin.x - 1e-4f);
            Assert.LessOrEqual(_rig.Focus.y, _rig.BoundsMax.y + 1e-4f);
            Assert.GreaterOrEqual(_rig.Focus.y, _rig.BoundsMin.y - 1e-4f);
        }

        [Test]
        public void WheelZoom_EasesOntoItsTarget()
        {
            var start = _rig.OrthographicSize;
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            _rig.ZoomAtScreen(center, FacilityCameraRig.WheelZoomStep);
            var target = _rig.TargetOrthographicSize;
            Assert.Less(target, start, "zooming in shrinks the target size");
            Assert.AreEqual(start, _rig.OrthographicSize, 1e-4f, "nothing moves until the next step");

            _rig.Step(Frame);
            Assert.Less(_rig.OrthographicSize, start);
            Assert.Greater(_rig.OrthographicSize, target, "eased, not snapped");

            Run(1f);
            Assert.AreEqual(target, _rig.OrthographicSize, 1e-3f);
            AssertInsideBounds();
        }

        [Test]
        public void WheelZoom_WithNoSmoothing_IsImmediate()
        {
            _rig.ConfigureFeel(0f, 0f, 0f, 0f);
            var start = _rig.OrthographicSize;
            _rig.ZoomAtScreen(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), FacilityCameraRig.WheelZoomStep);
            Assert.AreEqual(start / FacilityCameraRig.WheelZoomStep, _rig.OrthographicSize, 1e-3f);
        }

        [Test]
        public void PanInertia_CarriesOn_ThenStops_InsideTheBounds()
        {
            for (var i = 0; i < 5; i++)
            {
                _rig.PanScreenDelta(new Vector2(-12f, 0f));
                _rig.Step(Frame);
            }

            var released = _rig.Focus;
            _rig.ReleasePan();
            Assert.Greater(_rig.PanVelocity.magnitude, 0f, "the drag's speed is kept");
            _rig.Step(Frame);
            Assert.Greater(Vector2.Distance(released, _rig.Focus), 0f, "the view glides on after release");

            Run(3f);
            Assert.AreEqual(Vector2.zero, _rig.PanVelocity, "and comes to a stop");
            AssertInsideBounds();
        }

        [Test]
        public void PanInertia_StopsAtTheBounds()
        {
            for (var i = 0; i < 5; i++)
            {
                _rig.PanScreenDelta(new Vector2(-4000f, 0f));
                _rig.Step(Frame);
            }

            _rig.ReleasePan();
            Run(3f);
            AssertInsideBounds();
            Assert.AreEqual(Vector2.zero, _rig.PanVelocity);
        }

        [Test]
        public void HoldStill_StopsInertia_AndAStaleReleaseKeepsNoSpeed()
        {
            _rig.PanScreenDelta(new Vector2(-30f, 0f));
            _rig.Step(Frame);
            _rig.ReleasePan();
            _rig.HoldStill();
            Assert.AreEqual(Vector2.zero, _rig.PanVelocity);
            Assert.AreEqual(0f, _rig.ZoomVelocity);

            _rig.PanScreenDelta(new Vector2(-30f, 0f));
            Run(FacilityCameraRig.ReleaseWindow * 3f);
            _rig.ReleasePan();
            Assert.AreEqual(Vector2.zero, _rig.PanVelocity, "a finger that stopped before lifting throws nothing");
        }

        [Test]
        public void PinchInertia_KeepsZooming_ThenStops_WithinTheZoomLimits()
        {
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            for (var i = 0; i < 5; i++)
            {
                _rig.PinchAtScreen(center, 1.03f);
                _rig.Step(Frame);
            }

            _rig.ReleasePinch();
            Assert.Less(_rig.ZoomVelocity, 0f, "zooming in: the size keeps shrinking");
            var released = _rig.TargetOrthographicSize;
            Run(3f);
            Assert.Less(_rig.OrthographicSize, released);
            Assert.AreEqual(0f, _rig.ZoomVelocity);
            Assert.Greater(_rig.OrthographicSize, 0f);
            AssertInsideBounds();
        }

        [Test]
        public void OpenView_GlidesOntoTheStartFraming()
        {
            _rig.ResetView();
            var startSize = _rig.OrthographicSize;
            var startFocus = _rig.Focus;

            _rig.OpenView();
            Assert.IsTrue(_rig.IsGliding);
            Assert.Greater(_rig.OrthographicSize, startSize, "opens a little wider");

            var previous = _rig.OrthographicSize;
            var steps = Mathf.CeilToInt(FacilityCameraRig.DefaultIntroSeconds / Frame);
            for (var i = 0; i < steps; i++)
            {
                _rig.Step(Frame);
                Assert.LessOrEqual(_rig.OrthographicSize, previous + 1e-4f, "zooms in steadily");
                previous = _rig.OrthographicSize;
            }

            Assert.IsFalse(_rig.IsGliding);
            Assert.AreEqual(startSize, _rig.OrthographicSize, 1e-3f);
            Assert.AreEqual(startFocus.x, _rig.Focus.x, 1e-3f);
            Assert.AreEqual(startFocus.y, _rig.Focus.y, 1e-3f);
        }

        [Test]
        public void SetOpening_MovesTheOpening_WhileThePlayerHasNotMovedTheCamera()
        {
            var focus = new Vector2(3f, -5f);
            _rig.OpenView();
            _rig.Step(Frame);
            _rig.SetOpening(focus, 15f);
            Run(FacilityCameraRig.DefaultIntroSeconds + 0.1f);
            Assert.AreEqual(15f, _rig.OrthographicSize, 1e-3f, "the opening glide ends on the new view");
            Assert.Less(Vector2.Distance(focus, _rig.Focus), 1e-3f);
            Assert.IsFalse(_rig.HasMoved);

            _rig.SetOpening(focus, 15f);
            Assert.IsFalse(_rig.IsGliding, "the same view again does nothing");

            // Another ramp: eased over.
            _rig.SetOpening(new Vector2(6f, -4f), 19f);
            Assert.IsTrue(_rig.IsGliding);
            Assert.AreEqual(15f, _rig.OrthographicSize, 1e-3f, "from where it is, no jump");
            Run(FacilityCameraRig.OpeningChangeSeconds + 0.1f);
            Assert.AreEqual(19f, _rig.OrthographicSize, 1e-3f);

            // The player zooms: later openings leave the camera alone, a reset goes to the newest one.
            _rig.ZoomAtScreen(new Vector2(10f, 10f), 1.2f);
            Run(1f);
            Assert.IsTrue(_rig.HasMoved);
            var size = _rig.OrthographicSize;
            _rig.SetOpening(focus, 16f);
            Run(1f);
            Assert.AreEqual(size, _rig.OrthographicSize, 0.01f, "only the zoom's own easing goes on");
            _rig.ResetView();
            Assert.AreEqual(16f, _rig.OrthographicSize, 1e-4f);
        }

        [Test]
        public void ATouch_InterruptsTheGlide()
        {
            _rig.OpenView();
            _rig.Step(Frame);
            _rig.HoldStill();
            Assert.IsFalse(_rig.IsGliding);
            var size = _rig.OrthographicSize;
            Run(0.5f);
            Assert.AreEqual(size, _rig.OrthographicSize, 1e-4f);
        }

        [Test]
        public void GlideTo_KeepsItsTargetInsideTheBounds()
        {
            _rig.GlideTo(new Vector3(5000f, 0f, 5000f), 1000f, 0.4f);
            Run(0.5f);
            AssertInsideBounds();
            Assert.AreEqual(new Vector2(_rig.BoundsMax.x, _rig.BoundsMax.y), _rig.Focus);
        }

        [Test]
        public void FocusOn_StaysImmediate()
        {
            _rig.FocusOn(new Vector3(_rig.BoundsMin.x, 0f, _rig.BoundsMin.y));
            Assert.AreEqual(_rig.BoundsMin, _rig.Focus);
            Assert.IsFalse(_rig.IsGliding);
        }

        [Test]
        public void Step_DoesNotAllocate()
        {
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            _rig.Step(Frame);
            Assert.That(() =>
            {
                _rig.ZoomAtScreen(center, FacilityCameraRig.WheelZoomStep);
                for (var i = 0; i < 30; i++)
                    _rig.Step(Frame);
                _rig.PanScreenDelta(new Vector2(-10f, 4f));
                _rig.ReleasePan();
                _rig.PinchAtScreen(center, 1.02f);
                _rig.ReleasePinch();
                for (var i = 0; i < 30; i++)
                    _rig.Step(Frame);
            }, Is.Not.AllocatingGCMemory());
        }
    }

    /// <summary>The camera feel's pure easing helpers (no camera needed).</summary>
    public class FacilityCameraEasingTests
    {
        const float Frame = 1f / 60f;

        [Test]
        public void EaseToward_ApproachesTheTargetWithoutOvershoot_AndSnapsWithNoSmoothing()
        {
            var value = 10f;
            var previous = value;
            for (var i = 0; i < 60; i++)
            {
                value = FacilityCameraRig.EaseToward(value, 20f, Frame, 0.12f);
                Assert.GreaterOrEqual(value, previous);
                Assert.LessOrEqual(value, 20f);
                previous = value;
            }

            Assert.AreEqual(20f, value, 0.01f, "settled within a second");
            Assert.AreEqual(20f, FacilityCameraRig.EaseToward(10f, 20f, Frame, 0f));
            // One time constant covers ~63 % of the way, whatever the step size.
            Assert.AreEqual(10f + 10f * (1f - Mathf.Exp(-1f)), FacilityCameraRig.EaseToward(10f, 20f, 0.12f, 0.12f), 1e-4f);
        }

        [Test]
        public void DecayVelocity_SlowsExponentially_AndStopsWithNoDamping()
        {
            Assert.AreEqual(Mathf.Exp(-1f) * 4f, FacilityCameraRig.DecayVelocity(4f, 0.28f, 0.28f), 1e-4f);
            Assert.AreEqual(0f, FacilityCameraRig.DecayVelocity(4f, Frame, 0f));
            Assert.AreEqual(Vector2.zero, FacilityCameraRig.DecayVelocity(new Vector2(3f, -2f), Frame, 0f));
            var half = FacilityCameraRig.DecayVelocity(new Vector2(3f, -2f), 0.28f * Mathf.Log(2f), 0.28f);
            Assert.AreEqual(1.5f, half.x, 1e-4f);
            Assert.AreEqual(-1f, half.y, 1e-4f);
        }

        [Test]
        public void GlideEase_EasesInAndOut()
        {
            Assert.AreEqual(0f, FacilityCameraRig.GlideEase(-1f));
            Assert.AreEqual(0f, FacilityCameraRig.GlideEase(0f));
            Assert.AreEqual(0.5f, FacilityCameraRig.GlideEase(0.5f), 1e-5f);
            Assert.AreEqual(1f, FacilityCameraRig.GlideEase(1f));
            Assert.AreEqual(1f, FacilityCameraRig.GlideEase(3f));
            Assert.Less(FacilityCameraRig.GlideEase(0.1f), 0.1f, "starts slow");
            Assert.Greater(FacilityCameraRig.GlideEase(0.9f), 0.9f, "ends slow");
        }
    }
}
