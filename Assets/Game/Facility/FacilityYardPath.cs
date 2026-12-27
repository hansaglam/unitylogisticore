using System;
using System.Collections.Generic;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// One truck move in the yard, in yard space: metres, x east, y south, from the plot's north-west corner (the same
    /// axes as the backend cells, so cell x·c, y·c is a point; see <see cref="FacilityYardRoutes.ToWorld"/>). A pose is
    /// the truck root (the model's origin, <see cref="FacilityYardRoutes.RearOverhang"/> in front of the trailer's rear)
    /// and the trailer's heading, and the cab turned about the kingpin (<see cref="KingpinAhead"/> in front of the root).
    /// <para>
    /// Segments are straight lines and turns (<see cref="FacilityManoeuvre"/>), which an articulated truck can roll through
    /// without dragging a wheel. Runs of segments driven the same way form legs; the truck stands for
    /// <see cref="TurnPause"/> where it changes direction.
    /// </para>
    /// <para>
    /// Speeds are the tractor's (27 December): a truck pulls away at <see cref="Acceleration"/>, brakes at
    /// <see cref="Braking"/> and takes a bend no faster than <see cref="LateralAcceleration"/> allows, all of it softened over
    /// <see cref="Softening"/> so nothing jolts. A path that begins or ends out of sight on the main road is entered or
    /// left at full speed. The way is worked out once per path into a table by time.
    /// </para>
    /// </summary>
    public sealed class FacilityYardPath
    {
        /// <summary>Distance from the truck root forward to the kingpin, where the cab's fifth wheel turns under the trailer.</summary>
        public const float KingpinAhead = 5f;

        /// <summary>The largest angle between cab and trailer, degrees.</summary>
        public const float MaxArticulationDegrees = 58f;

        /// <summary>Seconds a truck stands where it changes from forward to reverse or back.</summary>
        public const float TurnPause = 0.6f;

        /// <summary>How hard a truck pulls away and brakes, m/s².</summary>
        public const float Acceleration = 2.6f;
        public const float Braking = 3f;

        /// <summary>The sideways acceleration a truck takes a bend with at most, m/s².</summary>
        public const float LateralAcceleration = 2.2f;

        /// <summary>Speed changes are averaged over this many seconds either side.</summary>
        public const float Softening = 0.3f;

        /// <summary>Spacing of the way-by-time table, seconds.</summary>
        public const float TableSeconds = 1f / 30f;

        public const float MinSegmentLength = 0.01f;

        /// <summary>Spacing of the speed limits along a leg, metres.</summary>
        const float SpeedStep = 0.25f;

        struct Segment
        {
            public bool Reverse;
            public Vector2 Start;
            public Vector2 End;
            /// <summary>The turn, or null for a straight line.</summary>
            public FacilityManoeuvre Turn;
            public Vector2 Origin;
            /// <summary>Distance the tractor covers on this segment.</summary>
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
            /// <summary>Distance into the leg every <see cref="TableSeconds"/>.</summary>
            public float[] Way;
        }

        readonly Segment[] _segments;
        readonly Leg[] _legs;

        FacilityYardPath(Segment[] segments, float forwardSpeed, float reverseSpeed, bool rollsIn, bool rollsOut)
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
                leg.StartTime = time;
                leg.Way = Drive(leg, leg.Reverse ? reverseSpeed : forwardSpeed, i == 0 && rollsIn, i == legs.Count - 1 && rollsOut);
                leg.MoveTime = (leg.Way.Length - 1) * TableSeconds;
                time += leg.MoveTime;
                legs[i] = leg;
            }

            _legs = legs.ToArray();
            Length = distance;
            Duration = time;
        }

        /// <summary>Total distance the tractor covers, in metres.</summary>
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
            Evaluate(0, 0f, out root, out heading, out _);
        }

        public void EndPose(out Vector2 root, out Vector2 heading)
        {
            var last = _segments.Length - 1;
            Evaluate(last, _segments[last].Length, out root, out heading, out _);
        }

        /// <summary>Pose after <paramref name="seconds"/> (clamped to 0..<see cref="Duration"/>).</summary>
        public void SampleSeconds(float seconds, out Vector2 root, out Vector2 heading)
        {
            At(seconds, out root, out heading, out _);
        }

        /// <summary>
        /// Pose after <paramref name="seconds"/> with the cab's heading: the trailer's root and heading as
        /// <see cref="SampleSeconds(float, out Vector2, out Vector2)"/>, and the cab turned about the kingpin.
        /// </summary>
        public void SampleSeconds(float seconds, out Vector2 root, out Vector2 heading, out Vector2 cabHeading)
        {
            At(seconds, out root, out heading, out var cab);
            cabHeading = Rotate(heading, cab);
        }

        /// <summary>The cab's angle from the trailer after <paramref name="seconds"/>, radians (positive turns yard +x towards +y).</summary>
        public float ArticulationAtSeconds(float seconds)
        {
            At(seconds, out _, out _, out var cab);
            return cab;
        }

        /// <summary>The largest cab angle anywhere on the path, radians (absolute).</summary>
        public float MaxArticulation
        {
            get
            {
                var max = 0f;
                for (var i = 0; i < _segments.Length; i++)
                {
                    if (_segments[i].Turn == null)
                        continue;
                    for (var d = 0f; d <= _segments[i].Length; d += SpeedStep)
                    {
                        Evaluate(i, d, out _, out _, out var cab);
                        max = Mathf.Max(max, Mathf.Abs(cab));
                    }
                }

                return max;
            }
        }

        void At(float seconds, out Vector2 root, out Vector2 heading, out float cab)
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

            ref var leg = ref _legs[legIndex];
            var distance = leg.StartDistance + WayAt(leg.Way, seconds - leg.StartTime);
            var last = leg.FirstSegment + leg.SegmentCount - 1;
            var index = leg.FirstSegment;
            while (index < last && distance >= _segments[index].StartDistance + _segments[index].Length)
                index++;
            Evaluate(index, distance - _segments[index].StartDistance, out root, out heading, out cab);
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

        /// <summary>Pose at normalized time <paramref name="t"/> (0..1 of <see cref="Duration"/>).</summary>
        public void Sample(float t, out Vector2 root, out Vector2 heading)
        {
            SampleSeconds((t > 0f ? (t < 1f ? t : 1f) : 0f) * Duration, out root, out heading);
        }

        static float WayAt(float[] way, float seconds)
        {
            var x = seconds / TableSeconds;
            if (!(x > 0f))
                return way[0];
            var i = (int)x;
            return i >= way.Length - 1 ? way[way.Length - 1] : Mathf.LerpUnclamped(way[i], way[i + 1], x - i);
        }

        /// <summary>
        /// A leg's way by time: the fastest drive within the cruising speed, the bends' limits and the truck's own
        /// acceleration and braking, from rest to rest (or at full speed at an end that rolls), then averaged over
        /// <see cref="Softening"/> either side. Runs once per leg.
        /// </summary>
        float[] Drive(Leg leg, float cruise, bool rollsIn, bool rollsOut)
        {
            var count = Mathf.Max(3, Mathf.CeilToInt(leg.Length / SpeedStep) + 1);
            var step = leg.Length / (count - 1);
            var speed = new float[count];
            var segment = leg.FirstSegment;
            for (var i = 0; i < count; i++)
            {
                var distance = leg.StartDistance + i * step;
                while (segment < leg.FirstSegment + leg.SegmentCount - 1 && distance >= _segments[segment].StartDistance + _segments[segment].Length)
                    segment++;
                var bend = Bend(segment, distance - _segments[segment].StartDistance);
                speed[i] = bend > 1e-4f ? Mathf.Min(cruise, Mathf.Sqrt(LateralAcceleration / bend)) : cruise;
            }

            if (!rollsIn)
                speed[0] = 0f;
            if (!rollsOut)
                speed[count - 1] = 0f;
            for (var i = 1; i < count; i++)
                speed[i] = Mathf.Min(speed[i], Mathf.Sqrt(speed[i - 1] * speed[i - 1] + 2f * Acceleration * step));
            for (var i = count - 2; i >= 0; i--)
                speed[i] = Mathf.Min(speed[i], Mathf.Sqrt(speed[i + 1] * speed[i + 1] + 2f * Braking * step));

            // The time each stretch takes at an even acceleration, then the way at even steps of time.
            var at = new float[count];
            for (var i = 1; i < count; i++)
                at[i] = at[i - 1] + 2f * step / (speed[i - 1] + speed[i]);
            var window = Mathf.Max(1, Mathf.RoundToInt(Softening / TableSeconds));
            var total = at[count - 1];
            var before = rollsIn ? 0f : window * TableSeconds;
            var after = rollsOut ? 0f : window * TableSeconds;
            var samples = Mathf.Max(2, Mathf.CeilToInt((before + total + after) / TableSeconds) + 1);
            // The table's last entry is the end of the way, to the instant.
            var stretch = (before + total + after) / ((samples - 1) * TableSeconds);
            var raw = new float[samples + window * 2];
            var cell = 0;
            for (var i = 0; i < raw.Length; i++)
            {
                var t = (i - window) * TableSeconds * stretch - before;
                if (t <= 0f)
                    raw[i] = speed[0] * t;
                else if (t >= total)
                    raw[i] = leg.Length + speed[count - 1] * (t - total);
                else
                {
                    while (cell < count - 2 && at[cell + 1] < t)
                        cell++;
                    var u = t - at[cell];
                    var push = (speed[cell + 1] - speed[cell]) / (at[cell + 1] - at[cell]);
                    raw[i] = cell * step + speed[cell] * u + 0.5f * push * u * u;
                }
            }

            var way = new float[samples];
            var weight = (window + 1) * (window + 1);
            for (var i = 0; i < samples; i++)
            {
                var sum = 0f;
                for (var k = -window; k <= window; k++)
                    sum += raw[i + window + k] * (window + 1 - Mathf.Abs(k));
                way[i] = Mathf.Clamp(sum / weight, 0f, leg.Length);
            }

            way[0] = 0f;
            way[samples - 1] = leg.Length;
            return way;
        }

        float Bend(int index, float along)
        {
            ref var segment = ref _segments[index];
            return segment.Turn == null ? 0f : segment.Turn.Bend(segment.Reverse ? segment.Length - along : along);
        }

        void Evaluate(int index, float along, out Vector2 root, out Vector2 heading, out float cab)
        {
            ref var segment = ref _segments[index];
            along = Mathf.Clamp(along, 0f, segment.Length);
            if (segment.Turn != null)
            {
                segment.Turn.Pose(segment.Reverse ? segment.Length - along : along, out root, out heading, out cab);
                root += segment.Origin;
                return;
            }

            var direction = (segment.End - segment.Start) / segment.Length;
            root = segment.Start + direction * along;
            heading = segment.Reverse ? -direction : direction;
            cab = 0f;
        }

        /// <summary>Builds a path from a start pose. Each segment must begin where the previous one ended.</summary>
        public sealed class Builder
        {
            readonly List<Segment> _segments = new List<Segment>();
            readonly float _forwardSpeed;
            readonly float _reverseSpeed;
            Vector2 _current;
            bool _rollsIn;
            bool _rollsOut;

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

            /// <summary>The truck comes in at full speed (from out of sight) instead of pulling away from rest.</summary>
            public Builder RollIn()
            {
                _rollsIn = true;
                return this;
            }

            /// <summary>The truck leaves at full speed (out of sight) instead of stopping.</summary>
            public Builder RollOut()
            {
                _rollsOut = true;
                return this;
            }

            public Builder LineTo(Vector2 end, bool reverse = false)
            {
                var length = Vector2.Distance(_current, end);
                if (!(length >= MinSegmentLength) || float.IsInfinity(length))
                    return this;
                _segments.Add(new Segment { Reverse = reverse, Start = _current, End = end, Length = length });
                _current = end;
                return this;
            }

            /// <summary>
            /// A turn from <paramref name="origin"/> (see <see cref="FacilityManoeuvre"/>), driven forward from its start to its
            /// end or, with <paramref name="reverse"/>, backwards from its end to its start. The path's current point must be there.
            /// </summary>
            public Builder Turn(FacilityManoeuvre turn, Vector2 origin, bool reverse = false)
            {
                if (turn == null)
                    throw new ArgumentNullException(nameof(turn));
                turn.Pose(reverse ? turn.Length : 0f, out var from, out _, out _);
                turn.Pose(reverse ? 0f : turn.Length, out var to, out _, out _);
                if ((origin + from - _current).sqrMagnitude > 0.0001f)
                    throw new ArgumentException("A turn must start where the path is.", nameof(origin));
                _segments.Add(new Segment { Reverse = reverse, Start = origin + from, End = origin + to, Turn = turn, Origin = origin, Length = turn.Length });
                _current = origin + to;
                return this;
            }

            public FacilityYardPath Build()
            {
                if (_segments.Count == 0)
                    throw new InvalidOperationException("A path needs at least one segment.");
                return new FacilityYardPath(_segments.ToArray(), _forwardSpeed, _reverseSpeed, _rollsIn, _rollsOut);
            }
        }
    }
}
