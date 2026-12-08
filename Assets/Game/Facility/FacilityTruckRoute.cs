using System;
using System.Collections.Generic;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// A flat path of straight and circular segments that a truck follows over one loop state, sampled by
    /// normalized time. Runs of segments driven the same way (forward or in reverse) form legs; the truck
    /// eases in and out of every leg, so it stops where it changes direction, and reverse legs take
    /// <see cref="ReverseTimeScale"/> times longer per metre. The heading returned is where the cab points,
    /// which is against the travel direction on reverse segments. Sampling does not allocate.
    /// </summary>
    public sealed class FacilityTruckRoute
    {
        public const float ReverseTimeScale = 1.6f;
        public const float MinSegmentLength = 0.01f;

        /// <summary>Where the cab points while the truck stands at the ramp: the dock faces world -Z.</summary>
        public static readonly Vector3 DockedHeading = Vector3.back;

        struct Segment
        {
            public bool IsArc;
            public bool Reverse;
            public Vector3 Start;
            public Vector3 End;
            public Vector3 Center;
            public float Radius;
            public float StartAngle;
            public float Sweep;
            public float Length;
            public float StartDistance;

            public void Evaluate(float distance, out Vector3 position, out Vector3 direction)
            {
                if (!IsArc)
                {
                    direction = (End - Start) / Length;
                    position = Start + direction * distance;
                    return;
                }

                var angle = StartAngle + Sweep * (distance / Length);
                var cos = Mathf.Cos(angle);
                var sin = Mathf.Sin(angle);
                position = new Vector3(Center.x + cos * Radius, Center.y, Center.z + sin * Radius);
                direction = Sweep > 0f ? new Vector3(-sin, 0f, cos) : new Vector3(sin, 0f, -cos);
            }
        }

        struct Leg
        {
            public int FirstSegment;
            public int SegmentCount;
            public bool Reverse;
            public float StartDistance;
            public float Length;
            public float StartTime;
            public float Duration;
        }

        readonly Segment[] _segments;
        readonly Leg[] _legs;

        FacilityTruckRoute(Segment[] segments)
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

            Length = distance;

            var totalWeight = 0f;
            for (var i = 0; i < legs.Count; i++)
                totalWeight += Weight(legs[i]);

            var time = 0f;
            for (var i = 0; i < legs.Count; i++)
            {
                var leg = legs[i];
                leg.StartTime = time;
                leg.Duration = i == legs.Count - 1 ? 1f - time : Weight(leg) / totalWeight;
                time += leg.Duration;
                legs[i] = leg;
            }

            _legs = legs.ToArray();
        }

        /// <summary>Total path length in world units.</summary>
        public float Length { get; }

        public int SegmentCount => _segments.Length;

        public int LegCount => _legs.Length;

        public Vector3 Start => _segments[0].Start;

        public Vector3 End => _segments[_segments.Length - 1].End;

        /// <summary>Normalized time at which a leg starts; the truck stands still there.</summary>
        public float LegStartTime(int leg)
        {
            return _legs[leg].StartTime;
        }

        /// <summary>Position and cab heading at normalized time <paramref name="t"/> (clamped to 0..1).</summary>
        public void Sample(float t, out Vector3 position, out Vector3 heading)
        {
            if (!(t > 0f))
                t = 0f;
            else if (t > 1f)
                t = 1f;

            var legIndex = _legs.Length - 1;
            for (var i = 0; i < _legs.Length - 1; i++)
            {
                if (t < _legs[i + 1].StartTime)
                {
                    legIndex = i;
                    break;
                }
            }

            var leg = _legs[legIndex];
            var u = leg.Duration > 0f ? Mathf.Clamp01((t - leg.StartTime) / leg.Duration) : 1f;
            var eased = u * u * (3f - 2f * u);
            var distance = leg.StartDistance + eased * leg.Length;

            var last = leg.FirstSegment + leg.SegmentCount - 1;
            var index = last;
            for (var i = leg.FirstSegment; i < last; i++)
            {
                if (distance < _segments[i].StartDistance + _segments[i].Length)
                {
                    index = i;
                    break;
                }
            }

            var segment = _segments[index];
            var along = Mathf.Clamp(distance - segment.StartDistance, 0f, segment.Length);
            segment.Evaluate(along, out position, out var direction);
            heading = segment.Reverse ? -direction : direction;
        }

        /// <summary>
        /// World rotation for a truck whose cab points along <paramref name="heading"/>. The truck model's
        /// cab sits on its local -Z, so <see cref="DockedHeading"/> gives the identity rotation.
        /// </summary>
        public static Quaternion TruckRotation(Vector3 heading)
        {
            heading.y = 0f;
            if (heading.sqrMagnitude < 1e-8f)
                heading = DockedHeading;

            return Quaternion.LookRotation(-heading, Vector3.up);
        }

        /// <summary>
        /// Drive in from the east along a lane, turn left towards the road side of the dock, stop at the
        /// staging point <paramref name="stagingDistance"/> in front of the ramp, then back straight onto it.
        /// The dock faces world -Z; <paramref name="docked"/> is the truck's position at the ramp.
        /// </summary>
        public static FacilityTruckRoute Arrival(Vector3 docked, float stagingDistance, float turnRadius, float travelDistance)
        {
            Validate(stagingDistance, turnRadius, travelDistance);
            var staging = docked + new Vector3(0f, 0f, -stagingDistance);
            var center = staging + new Vector3(turnRadius, 0f, 0f);
            var turnIn = center + new Vector3(0f, 0f, turnRadius);
            return new Builder(turnIn + new Vector3(travelDistance, 0f, 0f))
                .LineTo(turnIn)
                .ArcAround(center, 90f)
                .LineTo(docked, reverse: true)
                .Build();
        }

        /// <summary>Pull forward off the ramp to the staging point, turn left and drive away east.</summary>
        public static FacilityTruckRoute Departure(Vector3 docked, float stagingDistance, float turnRadius, float travelDistance)
        {
            Validate(stagingDistance, turnRadius, travelDistance);
            var staging = docked + new Vector3(0f, 0f, -stagingDistance);
            var center = staging + new Vector3(turnRadius, 0f, 0f);
            var turnOut = center + new Vector3(0f, 0f, -turnRadius);
            return new Builder(docked)
                .LineTo(staging)
                .ArcAround(center, 90f)
                .LineTo(turnOut + new Vector3(travelDistance, 0f, 0f))
                .Build();
        }

        static void Validate(float stagingDistance, float turnRadius, float travelDistance)
        {
            if (!(stagingDistance >= MinSegmentLength) || float.IsInfinity(stagingDistance))
                throw new ArgumentOutOfRangeException(nameof(stagingDistance));
            if (!(turnRadius >= MinSegmentLength) || float.IsInfinity(turnRadius))
                throw new ArgumentOutOfRangeException(nameof(turnRadius));
            if (!(travelDistance >= MinSegmentLength) || float.IsInfinity(travelDistance))
                throw new ArgumentOutOfRangeException(nameof(travelDistance));
        }

        static float Weight(Leg leg)
        {
            return leg.Length * (leg.Reverse ? ReverseTimeScale : 1f);
        }

        /// <summary>Builds a route from a start point. Every segment stays at the start's height.</summary>
        public sealed class Builder
        {
            readonly List<Segment> _segments = new List<Segment>();
            Vector3 _current;

            public Builder(Vector3 start)
            {
                _current = start;
            }

            public Builder LineTo(Vector3 end, bool reverse = false)
            {
                end.y = _current.y;
                var length = Vector3.Distance(_current, end);
                if (!(length >= MinSegmentLength) || float.IsInfinity(length))
                    throw new ArgumentException("A route segment needs a length.", nameof(end));

                _segments.Add(new Segment
                {
                    Reverse = reverse,
                    Start = _current,
                    End = end,
                    Length = length
                });
                _current = end;
                return this;
            }

            /// <summary>An arc around <paramref name="center"/>; a positive sweep turns from world +X towards +Z.</summary>
            public Builder ArcAround(Vector3 center, float sweepDegrees, bool reverse = false)
            {
                center.y = _current.y;
                var dx = _current.x - center.x;
                var dz = _current.z - center.z;
                var radius = Mathf.Sqrt(dx * dx + dz * dz);
                if (!(radius >= MinSegmentLength) || float.IsInfinity(radius))
                    throw new ArgumentException("An arc needs a radius.", nameof(center));
                if (!(Mathf.Abs(sweepDegrees) >= 0.1f) || Mathf.Abs(sweepDegrees) > 360f)
                    throw new ArgumentOutOfRangeException(nameof(sweepDegrees));

                var startAngle = Mathf.Atan2(dz, dx);
                var sweep = sweepDegrees * Mathf.Deg2Rad;
                var endAngle = startAngle + sweep;
                var end = new Vector3(center.x + Mathf.Cos(endAngle) * radius, _current.y, center.z + Mathf.Sin(endAngle) * radius);

                _segments.Add(new Segment
                {
                    IsArc = true,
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

            public FacilityTruckRoute Build()
            {
                if (_segments.Count == 0)
                    throw new InvalidOperationException("A route needs at least one segment.");

                return new FacilityTruckRoute(_segments.ToArray());
            }
        }
    }
}
