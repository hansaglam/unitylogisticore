using System;
using LogistiCore.Facility;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner, 27 Dec: the truck on the map trembled, caught and seemed to leave its road. It followed every kink of the drawn
    /// road (one every few screen points, up to a right angle) in steps of 7.5 degrees, and folded up in them. Now it glides:
    /// it turns evenly, never folds, stays on its road, and a clock set anew by the backend does not make it hop.
    /// </summary>
    public sealed class MapTruckGlideTests
    {
        const float Frame = 1f / 60f;
        const float Width = 844f;
        const float Height = 390f;

        static readonly DateTime Start = new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);

        GameObject _cameraObject;
        GameObject _layerObject;
        MapRouteLayer _layer;
        DateTime _now;

        [SetUp]
        public void SetUp()
        {
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            _now = Start;
            MapDispatchDemo.UseClockForTests(() => _now);
            _cameraObject = new GameObject("GlideTestCamera", typeof(Camera)) { hideFlags = HideFlags.DontSave };
            var camera = _cameraObject.GetComponent<Camera>();
            camera.orthographic = true;
            _layerObject = new GameObject(MapRouteLayer.ObjectName) { hideFlags = HideFlags.DontSave };
            _layer = MapRouteLayer.Create(_layerObject, camera);
            _layer.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.High);
            _layer.Clock = () => _now;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_layerObject);
            Object.DestroyImmediate(_cameraObject);
            MapDispatchDemo.End();
            MapDispatch.ResetForTests();
            MapDispatchDemo.UseClockForTests(null);
            MapJobsEquipmentSelection.Clear();
        }

        void Depart(string job)
        {
            MapDispatchDemo.Begin();
            Assert.IsTrue(MapDispatch.Jobs.TryGet(job, out var offer));
            Assert.IsTrue(MapDispatch.ChooseRoute(job, offer.RouteOptions[0].RouteId));
            Assert.IsTrue(MapDispatch.TryAccept(job));
            Assert.IsTrue(MapDispatch.Jobs.TryGet(job, out var accepted));
            MapJobsEquipmentSelection.Sync(accepted, MapDispatch.Jobs, MapDispatch.Fleet);
            Assert.IsTrue(MapDispatch.TryStart(job));
            _layer.Sync(MapDispatch.Road);
            _layer.Tick(MapRouteLayer.DrawSeconds * 2f);
        }

        /// <summary>The way a half of the truck points on screen: its drawing's heading and the turn on top.</summary>
        static float Drawn(SpriteRenderer half, int heading)
        {
            var a = MapTruckSheet.Radians(heading);
            var up = Mathf.Cos(a) * Mathf.Sin(MapTruckSheet.Pitch * Mathf.Deg2Rad);
            return Mathf.Atan2(up, Mathf.Sin(a)) * Mathf.Rad2Deg + half.transform.localEulerAngles.z;
        }

        float OffRoad(Vector2 p)
        {
            var best = float.MaxValue;
            for (var i = 1; i < _layer.SlotPointCount(0); i++)
            {
                var a = _layer.SlotPoint(0, i - 1);
                var b = _layer.SlotPoint(0, i) - a;
                var t = Mathf.Clamp01(Vector2.Dot(p - a, b) / Mathf.Max(1e-12f, b.sqrMagnitude));
                best = Mathf.Min(best, Vector2.Distance(p, a + b * t));
            }

            return best;
        }

        [TestCase(MapDispatchDemo.JobKayseri, 1f)]
        [TestCase(MapDispatchDemo.JobKayseri, 2f)]
        [TestCase(MapDispatchDemo.JobYalova, 1f)]
        [TestCase(MapDispatchDemo.JobIzmir, 1.5f)]
        [TestCase(MapDispatchDemo.JobAntalya, 1f)]
        public void Truck_TurnsEvenly_NeverFoldsUp_AndStaysOnItsRoad(string job, float zoom)
        {
            Depart(job);
            var ortho = MapFrames.MinimumOrthographicSize(Width / Height) * zoom;
            _cameraObject.GetComponent<Camera>().orthographicSize = ortho;
            var point = MapMarkerLod.UnitsPerPixel(ortho, Height) * MapCommandLayout.PointScale(Width, Height);
            var was = Vector2.zero;
            float cabWas = 0f, trailerWas = 0f, turn = 0f, bend = 0f, off = 0f, step = 0f;
            int shown = -1, before = -1, flicks = 0, frames = 0;
            var changed = 0;
            while (_layer.SlotShare(0) < 0.999f && frames < 40000)
            {
                _now = _now.AddSeconds(Frame);
                _layer.Tick(Frame);
                _layer.Place(Vector2.zero, ortho, Width, Height, null, 0);
                var at = _layer.SlotBase(0);
                var cab = Drawn(_layer.SlotVehicle(0), _layer.SlotCabHeading(0));
                var trailer = Drawn(_layer.SlotTrailer(0), _layer.SlotTrailerHeading(0));
                if (frames > 0)
                {
                    turn = Mathf.Max(turn, Mathf.Abs(Mathf.DeltaAngle(cabWas, cab)), Mathf.Abs(Mathf.DeltaAngle(trailerWas, trailer)));
                    step = Mathf.Max(step, Vector2.Distance(was, at) / point);
                }

                if (_layer.SlotCabHeading(0) != shown)
                {
                    if (_layer.SlotCabHeading(0) == before && frames - changed < 30)
                        flicks++;
                    before = shown;
                    shown = _layer.SlotCabHeading(0);
                    changed = frames;
                }

                bend = Mathf.Max(bend, Mathf.Abs(Mathf.DeltaAngle(cab, trailer)));
                off = Mathf.Max(off, OffRoad(at) / point);
                was = at;
                cabWas = cab;
                trailerWas = trailer;
                frames++;
            }

            TestContext.WriteLine(job + " x" + zoom + ": " + frames + " frames, turn " + turn.ToString("0.00") + " deg a frame, bend " + bend.ToString("0") + ", off the line " + off.ToString("0.0") + " pt, step " + step.ToString("0.000") + " pt, flicks " + flicks);
            Assert.Greater(frames, 1000);
            Assert.Less(turn, 1f, "degrees in one frame: no jerk (a drawing's step is 7.5)");
            Assert.LessOrEqual(bend, MapRouteLayer.MaxBendDegrees + 0.5f, "cab and trailer never fold up");
            Assert.Less(off, 4f, "points from the middle of the road: the line stays under the truck");
            Assert.Less(step, 0.12f, "points in one frame");
            Assert.AreEqual(0, flicks, "no drawing flicks back within half a second");
        }

        [Test]
        public void Truck_StartsAndEndsExactlyWhereItsRoadDoes()
        {
            Depart(MapDispatchDemo.JobKayseri);
            _layer.Place(Vector2.zero, 6f, Width, Height, null, 0);
            Assert.Less(Vector2.Distance(_layer.SlotPoint(0, 0), _layer.SlotBase(0)), 1e-3f);
            _now = _now.AddHours(2);
            _layer.Tick(Frame);
            _layer.Place(Vector2.zero, 6f, Width, Height, null, 0);
            Assert.Less(Vector2.Distance(_layer.SlotPoint(0, _layer.SlotPointCount(0) - 1), _layer.SlotBase(0)), 1e-3f);
        }

        [Test]
        public void Glide_EvensOutAClockThatIsSetAnew_AndNeverRunsBackwards()
        {
            var random = new System.Random(7);
            var clock = Start.Ticks;
            var shown = clock;
            var offset = 0d;
            var real = 0d;
            for (var frame = 1; frame < 20000; frame++)
            {
                // Frames of uneven length; every few seconds the backend answers and sets the clock up to 0.4 s off.
                var dt = 0.012f + (float)random.NextDouble() * 0.012f;
                real += dt;
                if (frame % 400 == 0)
                    offset = random.NextDouble() * 0.8d - 0.4d;
                clock = Start.Ticks + (long)((real + offset) * TimeSpan.TicksPerSecond);
                var next = MapRouteLayer.Glide(shown, clock, dt);
                var speed = (next - shown) / (double)TimeSpan.TicksPerSecond / dt;
                Assert.That(speed, Is.InRange(1d - MapRouteLayer.ClockCatchUp - 0.01d, 1d + MapRouteLayer.ClockCatchUp + 0.01d), "frame " + frame);
                shown = next;
                if (frame % 400 == 399)
                    Assert.Less(Math.Abs(clock - shown) / (double)TimeSpan.TicksPerSecond, 0.05d, "it has caught up by the next answer");
            }

            Assert.AreEqual(clock + 50000000L, MapRouteLayer.Glide(shown, clock + 50000000L, Frame), "five seconds off: straight there");
            Assert.AreEqual(clock, MapRouteLayer.Glide(shown, clock, 0.5f), "after a hitch: straight there");
        }

        [Test]
        public void Track_IsTheRoadItself_WhereTheRoadIsStraight()
        {
            var points = new[] { new Vector2(3f, 4f), new Vector2(9f, 12f) };
            var cumulative = new float[2];
            MapRouteMesh.Measure(points, cumulative, 2);
            var track = new MapTruckTrack(8);
            track.Lay(points, cumulative, 2);
            for (var length = -2f; length <= 12f; length += 0.5f)
            {
                var expected = new Vector2(3f, 4f) + new Vector2(0.6f, 0.8f) * length;
                Assert.Less(Vector2.Distance(expected, track.At(length, 1.5f)), 1e-4f, "at " + length);
            }
        }
    }
}
