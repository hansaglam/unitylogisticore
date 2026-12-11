using System;
using System.Collections.Generic;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// One truck move in the yard, in yard space: metres, x east, y south, from the plot's north-west corner (the same
    /// axes as the backend cells, so cell x·c, y·c is a point; see <see cref="FacilityYardRoutes.ToWorld"/>). A pose is
    /// the truck root (the model's origin, <see cref="FacilityYardRoutes.RearOverhang"/> in front of the trailer's rear)
    /// and the cab heading.
    /// <para>
    /// Segments are straight lines and circular arcs, on which the cab follows the travel direction (against it when
    /// reversing), and swings: the yard's dock manoeuvre, where the trailer's rear and the heading move together on a
    /// fixed curve (<see cref="FacilitySwing"/>), into or out of a bay or a waiting place. Runs of segments driven the
    /// same way form legs; a truck speeds up and slows down within each leg (constant acceleration over
    /// <see cref="EaseDistance"/>) and stands for <see cref="TurnPause"/> where it changes direction, so the path has a
    /// duration in seconds. The speed ramps are raised-cosine (no jolt where the truck pulls away or stops); they cover
    /// the same distance in the same time as constant acceleration would.
    /// </para>
    /// <para>
    /// The pose is the trailer's. The cab turns separately about the kingpin (<see cref="KingpinAhead"/> in front of the
    /// root) like a real tractor unit: it points the way the kingpin travels, smoothed over
    /// <see cref="ArticulationSmoothing"/> metres, capped at <see cref="MaxArticulationDegrees"/> and back to straight at
    /// the path's ends. It is worked out once per path into
    /// a table by distance, so the view and the yard's collision sampling read the very same cab pose.
    /// </para>
    /// </summary>
    public sealed class FacilityYardPath
    {
        /// <summary>Distance over which a truck speeds up at the start of a leg and slows down at its end.</summary>
        public const float EaseDistance = 5f;

        /// <summary>Distance from the truck root forward to the kingpin, where the cab's fifth wheel turns under the trailer.</summary>
        public const float KingpinAhead = 5f;

        /// <summary>The largest angle between cab and trailer, degrees.</summary>
        public const float MaxArticulationDegrees = 34f;

        /// <summary>
        /// Share of the kinematic angle the cab shows. The yard's lanes are tighter than a real truck's swept path (its
        /// trailer turns about its own centre at the gate), so the full angle would put the cab's corner into the
        /// waiting places; this keeps the turn readable and inside the claimed zones.
        /// </summary>
        public const float ArticulationGain = 0.65f;

        /// <summary>Metres of path either side over which the cab's angle is averaged.</summary>
        public const float ArticulationSmoothing = 1.5f;

        /// <summary>Metres at each end of a path over which the cab comes back in line (trucks start and park straight).</summary>
        public const float ArticulationEndBlend = 2.5f;

        /// <summary>Spacing of the articulation table, metres of path distance.</summary>
        public const float ArticulationStep = 0.1f;

        /// <summary>Seconds a truck stands where it changes from forward to reverse or back.</summary>
        public const float TurnPause = 0.6f;

        public const float MinSegmentLength = 0.01f;

        enum Kind
        {
            Line = 0,
            Arc = 1,
            Swing = 2
        }

        struct Segment
        {
            public Kind Kind;
            public bool Reverse;
            public Vector2 Start;
            public Vector2 End;
            public Vector2 Center;
            public float Radius;
            public float StartAngle;
            public float Sweep;
            public FacilitySwing Swing;
            public bool SwingBackwards;
            /// <summary>Distance the truck covers on this segment (for a swing, its farthest-moving point's path).</summary>
            public float Length;
            public float StartDistance;
        }

        struct Leg
        {
            public int FirstSegment;
            public int SegmentCount;
            public bool Reverse;
            public float StartDistance;
            public float Length;
            public float StartTime;
            public float MoveTime;
            public float Speed;
            public float Ease;
        }

        readonly Segment[] _segments;
        readonly Leg[] _legs;
        readonly float[] _articulation;

        FacilityYardPath(Segment[] segments, float forwardSpeed, float reverseSpeed)
        {
            _segments = segments;
            var legs = new List<Leg>();
            var distance = 0f;
            for (var i = 0; i < segments.Length; i++)
            {
                if (i == 0 || segments[i].Reverse != segments[i - 1].Reverse)
                    legs.Add(new Leg { FirstSegment = i, Reverse = segments[i].Reverse, StartDistance = distance });

                var leg = legs[legs.Count - 1];
                leg.SegmentCount++;
                leg.Length += segments[i].Length;
                legs[legs.Count - 1] = leg;
                segments[i].StartDistance = distance;
                distance += segments[i].Length;
            }

            var time = 0f;
            for (var i = 0; i < legs.Count; i++)
            {
                var leg = legs[i];
                if (i > 0)
                    time += TurnPause;
                leg.Speed = leg.Reverse ? reverseSpeed : forwardSpeed;
                leg.Ease = Mathf.Min(EaseDistance, leg.Length * 0.5f);
                leg.StartTime = time;
                leg.MoveTime = (leg.Length + 2f * leg.Ease) / leg.Speed;
                time += leg.MoveTime;
                legs[i] = leg;
            }

            _legs = legs.ToArray();
            Length = distance;
            Duration = time;
            _articulation = BuildArticulation();
        }

        /// <summary>Total distance covered, in metres.</summary>
        public float Length { get; }

        /// <summary>Seconds from the first pose to the last, pauses included.</summary>
        public float Duration { get; }

        public int SegmentCount => _segments.Length;

        public int LegCount => _legs.Length;

        /// <summary>Whether leg <paramref name="leg"/> is driven in reverse.</summary>
        public bool IsReverseLeg(int leg) => _legs[leg].Reverse;

        /// <summary>Seconds into the path at which leg <paramref name="leg"/> starts moving.</summary>
        public float LegStartSeconds(int leg) => _legs[leg].StartTime;

        public float LegMoveSeconds(int leg) => _legs[leg].MoveTime;

        public void StartPose(out Vector2 root, out Vector2 heading)
        {
            Evaluate(0, 0f, out root, out heading);
        }

        public void EndPose(out Vector2 root, out Vector2 heading)
        {
            var last = _segments.Length - 1;
            Evaluate(last, _segments[last].Length, out root, out heading);
        }

        /// <summary>Pose after <paramref name="seconds"/> (clamped to 0..<see cref="Duration"/>).</summary>
        public void SampleSeconds(float seconds, out Vector2 root, out Vector2 heading)
        {
            var distance = DistanceAtSeconds(seconds, out var first, out var last);
            EvaluateAt(distance, first, last, out root, out heading);
        }

        /// <summary>
        /// Pose after <paramref name="seconds"/> with the cab's heading: the trailer's root and heading as
        /// <see cref="SampleSeconds(float, out Vector2, out Vector2)"/>, and the cab turned about the kingpin.
        /// </summary>
        public void SampleSeconds(float seconds, out Vector2 root, out Vector2 heading, out Vector2 cabHeading)
        {
            var distance = DistanceAtSeconds(seconds, out var first, out var last);
            EvaluateAt(distance, first, last, out root, out heading);
            cabHeading = Rotate(heading, ArticulationAt(distance));
        }

        /// <summary>The cab's angle from the trailer after <paramref name="seconds"/>, radians (positive turns yard +x towards +y).</summary>
        public float ArticulationAtSeconds(float seconds)
        {
            return ArticulationAt(DistanceAtSeconds(seconds, out _, out _));
        }

        /// <summary>The largest cab angle anywhere on the path, radians (absolute).</summary>
        public float MaxArticulation
        {
            get
            {
                var max = 0f;
                for (var i = 0; i < _articulation.Length; i++)
                    max = Mathf.Max(max, Mathf.Abs(_articulation[i]));
                return max;
            }
        }

        /// <summary>Path distance after <paramref name="seconds"/>, and the segments of the leg it is on.</summary>
        float DistanceAtSeconds(float seconds, out int first, out int last)
        {
            if (!(seconds > 0f))
                seconds = 0f;
            else if (seconds > Duration)
                seconds = Duration;

            var legIndex = 0;
            for (var i = _legs.Length - 1; i > 0; i--)
            {
                if (seconds >= _legs[i].StartTime)
                {
                    legIndex = i;
                    break;
                }
            }

            var leg = _legs[legIndex];
            first = leg.FirstSegment;
            last = leg.FirstSegment + leg.SegmentCount - 1;
            return leg.StartDistance + DistanceAt(leg, seconds - leg.StartTime);
        }

        /// <summary>Pose at path distance <paramref name="distance"/>, searched in segments <paramref name="first"/>..<paramref name="last"/>.</summary>
        void EvaluateAt(float distance, int first, int last, out Vector2 root, out Vector2 heading)
        {
            var index = last;
            for (var i = first; i < last; i++)
            {
                if (distance < _segments[i].StartDistance + _segments[i].Length)
                {
                    index = i;
                    break;
                }
            }

            Evaluate(index, Mathf.Clamp(distance - _segments[index].StartDistance, 0f, _segments[index].Length), out root, out heading);
        }

        float ArticulationAt(float distance)
        {
            var count = _articulation.Length;
            if (count == 0)
                return 0f;
            var x = distance / ArticulationStep;
            if (!(x > 0f))
                return _articulation[0];
            var i = (int)x;
            if (i >= count - 1)
                return _articulation[count - 1];
            return Mathf.Lerp(_articulation[i], _articulation[i + 1], x - i);
        }

        /// <summary><paramref name="v"/> turned by <paramref name="radians"/> (yard +x towards +y for positive angles).</summary>
        public static Vector2 Rotate(Vector2 v, float radians)
        {
            if (radians == 0f)
                return v;
            var cos = Mathf.Cos(radians);
            var sin = Mathf.Sin(radians);
            return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
        }

        /// <summary>
        /// Walks the path in <see cref="ArticulationStep"/> steps. The cab's fifth wheel sits over its drive axle, so the cab
        /// points the way the kingpin moves (against it when reversing): that angle to the trailer, capped, is smoothed
        /// over <see cref="ArticulationSmoothing"/> metres either side (so it neither lags nor jumps where the trailer's
        /// turn starts or stops) and both ends blend back to straight. Runs once per path (paths are built once).
        /// </summary>
        float[] BuildArticulation()
        {
            var count = Mathf.Max(2, Mathf.CeilToInt(Length / ArticulationStep) + 1);
            var raw = new float[count];
            var max = MaxArticulationDegrees * Mathf.Deg2Rad;
            EvaluateAt(0f, 0, _segments.Length - 1, out var previousRoot, out var previousHeading);
            var previousKingpin = previousRoot + previousHeading * KingpinAhead;
            var angle = 0f;
            for (var i = 1; i < count; i++)
            {
                var distance = Mathf.Min(Length, i * ArticulationStep);
                EvaluateAt(distance, 0, _segments.Length - 1, out var root, out var heading);
                var kingpin = root + heading * KingpinAhead;
                var travel = kingpin - previousKingpin;
                if (travel.sqrMagnitude > 1e-8f)
                {
                    var mid = previousHeading + heading;
                    mid = mid.sqrMagnitude > 1e-8f ? mid.normalized : heading;
                    // Signed angle from the trailer's heading to the kingpin's travel, folded into ±90° (reversing).
                    var between = Mathf.Atan2(mid.x * travel.y - mid.y * travel.x, mid.x * travel.x + mid.y * travel.y);
                    if (between > Mathf.PI * 0.5f)
                        between -= Mathf.PI;
                    else if (between < -Mathf.PI * 0.5f)
                        between += Mathf.PI;
                    between *= ArticulationGain;
                    angle = between > max ? max : between < -max ? -max : between;
                }

                raw[i] = angle;
                raw[i - 1] = i == 1 ? angle : raw[i - 1];
                previousRoot = root;
                previousHeading = heading;
                previousKingpin = kingpin;
            }

            var half = Mathf.Max(1, Mathf.RoundToInt(ArticulationSmoothing / ArticulationStep));
            var table = new float[count];
            for (var i = 0; i < count; i++)
            {
                // Triangle-weighted mean over ±half samples.
                var sum = 0f;
                var weight = 0f;
                for (var k = -half; k <= half; k++)
                {
                    var j = i + k;
                    if (j < 0 || j >= count)
                        continue;
                    var w = half + 1 - Mathf.Abs(k);
                    sum += raw[j] * w;
                    weight += w;
                }

                table[i] = weight > 0f ? sum / weight : 0f;
            }

            for (var i = 0; i < count; i++)
            {
                var distance = Mathf.Min(Length, i * ArticulationStep);
                var edge = Mathf.Min(distance, Length - distance);
                if (edge < ArticulationEndBlend)
                {
                    var k = edge / ArticulationEndBlend;
                    table[i] *= k * k * (3f - 2f * k);
                }
            }

            return table;
        }

        /// <summary>Pose at normalized time <paramref name="t"/> (0..1 of <see cref="Duration"/>).</summary>
        public void Sample(float t, out Vector2 root, out Vector2 heading)
        {
            SampleSeconds((t > 0f ? (t < 1f ? t : 1f) : 0f) * Duration, out root, out heading);
        }

        /// <summary>
        /// Distance into a leg after <paramref name="seconds"/> of it: a raised-cosine speed-up, cruise and a raised-cosine
        /// stop. Each ramp lasts 2·ease/v and covers ease metres, like constant acceleration would, so durations are the same.
        /// </summary>
        static float DistanceAt(Leg leg, float seconds)
        {
            if (!(seconds > 0f))
                return 0f;
            if (seconds >= leg.MoveTime)
                return leg.Length;

            var v = leg.Speed;
            var ease = leg.Ease;
            if (ease <= 0f)
                return Mathf.Min(leg.Length, v * seconds);

            var rampTime = 2f * ease / v;
            if (seconds < rampTime)
                return RampDistance(v, rampTime, seconds);
            var brakeStart = leg.MoveTime - rampTime;
            if (seconds <= brakeStart)
                return ease + v * (seconds - rampTime);
            var left = leg.MoveTime - seconds;
            return leg.Length - RampDistance(v, rampTime, left);
        }

        /// <summary>Distance covered <paramref name="t"/> into a speed-up from rest to <paramref name="v"/> over <paramref name="rampTime"/>: speed v·(1 − cos(πt/T))/2.</summary>
        static float RampDistance(float v, float rampTime, float t)
        {
            var w = Mathf.PI / rampTime;
            return 0.5f * v * (t - Mathf.Sin(w * t) / w);
        }

        void Evaluate(int index, float along, out Vector2 root, out Vector2 heading)
        {
            var segment = _segments[index];
            switch (segment.Kind)
            {
                case Kind.Swing:
                    var u = segment.Length > 0f ? along / segment.Length : 1f;
                    segment.Swing.Pose(segment.SwingBackwards ? 1f - u : u, out root, out heading);
                    return;
                case Kind.Arc:
                    var angle = segment.StartAngle + segment.Sweep * (along / segment.Length);
                    var cos = Mathf.Cos(angle);
                    var sin = Mathf.Sin(angle);
                    root = new Vector2(segment.Center.x + cos * segment.Radius, segment.Center.y + sin * segment.Radius);
                    var travel = segment.Sweep > 0f ? new Vector2(-sin, cos) : new Vector2(sin, -cos);
                    heading = segment.Reverse ? -travel : travel;
                    return;
                default:
                    var direction = (segment.End - segment.Start) / segment.Length;
                    root = segment.Start + direction * along;
                    heading = segment.Reverse ? -direction : direction;
                    return;
            }
        }

        /// <summary>Builds a path from a start pose. Each segment must begin where the previous one ended.</summary>
        public sealed class Builder
        {
            readonly List<Segment> _segments = new List<Segment>();
            readonly float _forwardSpeed;
            readonly float _reverseSpeed;
            Vector2 _current;

            public Builder(Vector2 start, float forwardSpeed, float reverseSpeed)
            {
                if (!(forwardSpeed > 0f) || float.IsInfinity(forwardSpeed))
                    throw new ArgumentOutOfRangeException(nameof(forwardSpeed));
                if (!(reverseSpeed > 0f) || float.IsInfinity(reverseSpeed))
                    throw new ArgumentOutOfRangeException(nameof(reverseSpeed));
                _current = start;
                _forwardSpeed = forwardSpeed;
                _reverseSpeed = reverseSpeed;
            }

            public Vector2 Current => _current;

            public Builder LineTo(Vector2 end, bool reverse = false)
            {
                var length = Vector2.Distance(_current, end);
                if (!(length >= MinSegmentLength) || float.IsInfinity(length))
                    return this;
                _segments.Add(new Segment { Kind = Kind.Line, Reverse = reverse, Start = _current, End = end, Length = length });
                _current = end;
                return this;
            }

            /// <summary>An arc around <paramref name="center"/>; a positive sweep turns from yard +x towards +y (east to south).</summary>
            public Builder ArcAround(Vector2 center, float sweepDegrees, bool reverse = false)
            {
                var offset = _current - center;
                var radius = offset.magnitude;
                if (!(radius >= MinSegmentLength) || float.IsInfinity(radius))
                    throw new ArgumentException("An arc needs a radius.", nameof(center));
                if (!(Mathf.Abs(sweepDegrees) >= 0.1f) || Mathf.Abs(sweepDegrees) > 360f)
                    throw new ArgumentOutOfRangeException(nameof(sweepDegrees));

                var startAngle = Mathf.Atan2(offset.y, offset.x);
                var sweep = sweepDegrees * Mathf.Deg2Rad;
                var end = center + new Vector2(Mathf.Cos(startAngle + sweep), Mathf.Sin(startAngle + sweep)) * radius;
                _segments.Add(new Segment
                {
                    Kind = Kind.Arc,
                    Reverse = reverse,
                    Start = _current,
                    End = end,
                    Center = center,
                    Radius = radius,
                    StartAngle = startAngle,
                    Sweep = sweep,
                    Length = radius * Mathf.Abs(sweep)
                });
                _current = end;
                return this;
            }

            /// <summary>
            /// A swing from its lane pose to its parked pose (<paramref name="backwards"/> false), or the other way. The
            /// truck reverses when it swings into the place and drives forward when it swings out. The path's current
            /// point must be the swing's start.
            /// </summary>
            public Builder Swing(FacilitySwing swing, bool backwards)
            {
                swing.Pose(backwards ? 1f : 0f, out var from, out _);
                swing.Pose(backwards ? 0f : 1f, out var to, out _);
                if ((from - _current).sqrMagnitude > 0.0001f)
                    throw new ArgumentException("A swing must start where the path is.", nameof(swing));
                _segments.Add(new Segment
                {
                    Kind = Kind.Swing,
                    Reverse = !backwards,
                    Start = from,
                    End = to,
                    Swing = swing,
                    SwingBackwards = backwards,
                    Length = swing.SweepLength()
                });
                _current = to;
                return this;
            }

            public FacilityYardPath Build()
            {
                if (_segments.Count == 0)
                    throw new InvalidOperationException("A path needs at least one segment.");
                return new FacilityYardPath(_segments.ToArray(), _forwardSpeed, _reverseSpeed);
            }
        }
    }

    /// <summary>
    /// The dock manoeuvre between a lane and a parking place (a bay or a waiting place) that opens onto it, in yard
    /// space. At u = 0 the truck stands on the lane, along it, cab towards <see cref="Direction"/> (+1 east, −1 west);
    /// at u = 1 it stands in the place's column, cab south (towards the lanes), its rear <see cref="EndRearOffset"/>
    /// short of the place's back. Between, the trailer's rear and the heading follow fixed curves (shape exponents), so
    /// the rear swings into the column while the cab stays on the lane.
    /// <para>
    /// The shapes were solved numerically for the v3.1 layout (FACILITY_CONTRACT §0.3: 8 m pitch, 4 m gaps, 4 m lanes,
    /// a 14.8 m truck 2.6 m wide): every pose stays at least 0.3 m clear of the trucks parked in the neighbouring places,
    /// of the structures behind the places, and of the far lane when the swing uses the entry lane. Tests sample the
    /// manoeuvres and check this; a different layout needs new shapes.
    /// </para>
    /// </summary>
    public readonly struct FacilitySwing
    {
        public FacilitySwing(
            float placeX,
            float laneY,
            float parkedRearY,
            int direction,
            float startRearOffset,
            float endRearOffset,
            float rearYPower,
            float rearXPower,
            float turnPower)
        {
            PlaceX = placeX;
            LaneY = laneY;
            ParkedRearY = parkedRearY;
            Direction = direction < 0 ? -1 : 1;
            StartRearOffset = startRearOffset;
            EndRearOffset = endRearOffset;
            RearYPower = rearYPower;
            RearXPower = rearXPower;
            TurnPower = turnPower;
        }

        /// <summary>x of the place's centre line.</summary>
        public float PlaceX { get; }

        /// <summary>y of the lane's centre line.</summary>
        public float LaneY { get; }

        /// <summary>y of the parked truck's rear (the ramp edge plus the dock gap).</summary>
        public float ParkedRearY { get; }

        /// <summary>The cab's direction on the lane: +1 east, −1 west.</summary>
        public int Direction { get; }

        /// <summary>Signed offset of the rear from <see cref="PlaceX"/> on the lane, before the swing (times <see cref="Direction"/>).</summary>
        public float StartRearOffset { get; }

        /// <summary>How far the rear stops short of <see cref="ParkedRearY"/> at the end of the swing; a straight leg covers the rest.</summary>
        public float EndRearOffset { get; }

        public float RearYPower { get; }
        public float RearXPower { get; }
        public float TurnPower { get; }

        /// <summary>The pose at <paramref name="u"/> (0 = on the lane, 1 = in the place's column).</summary>
        public void Pose(float u, out Vector2 root, out Vector2 heading)
        {
            u = u < 0f ? 0f : u > 1f ? 1f : u;
            var smooth = u * u * (3f - 2f * u);
            var turn = Mathf.PI * 0.5f * Mathf.Pow(smooth, TurnPower);
            var rearX = PlaceX + Direction * StartRearOffset * (1f - Mathf.Pow(u, RearXPower));
            var rearY = LaneY + (ParkedRearY + EndRearOffset - LaneY) * (1f - Mathf.Pow(1f - u, RearYPower));
            heading = new Vector2(Direction * Mathf.Cos(turn), Mathf.Sin(turn));
            root = new Vector2(rearX, rearY) + heading * FacilityYardRoutes.RearOverhang;
        }

        /// <summary>The longest distance any point of the truck (rear, root or cab front) travels during the swing.</summary>
        public float SweepLength()
        {
            const int steps = 64;
            Pose(0f, out var root, out var heading);
            var rear = root - heading * FacilityYardRoutes.RearOverhang;
            var front = root + heading * FacilityYardRoutes.FrontOverhang;
            float rearLength = 0f, rootLength = 0f, frontLength = 0f;
            for (var i = 1; i <= steps; i++)
            {
                Pose(i / (float)steps, out var nextRoot, out var nextHeading);
                var nextRear = nextRoot - nextHeading * FacilityYardRoutes.RearOverhang;
                var nextFront = nextRoot + nextHeading * FacilityYardRoutes.FrontOverhang;
                rearLength += Vector2.Distance(rear, nextRear);
                rootLength += Vector2.Distance(root, nextRoot);
                frontLength += Vector2.Distance(front, nextFront);
                rear = nextRear;
                root = nextRoot;
                front = nextFront;
            }

            return Mathf.Max(FacilityYardPath.MinSegmentLength, Mathf.Max(rearLength, Mathf.Max(rootLength, frontLength)));
        }
    }
}
