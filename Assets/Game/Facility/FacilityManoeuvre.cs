using System;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// A turn an articulated truck can really drive (27 December; before, the yard moved the truck's body along a curve and
    /// its trailer wheels went sideways for most of the way, so it looked like it slid). It is worked out from the wheels:
    /// the trailer's axle rolls along the trailer (or along its own steering angle, where the yard is too tight for a fixed
    /// axle), and the cab points the way the kingpin moves. Nothing is dragged, forwards or, over the same ground, in reverse.
    /// <para>
    /// A shape is a start pose, a length and two curves along it (cubic B-splines that start and end at zero): the cab's
    /// angle to the trailer and the trailer wheels' steering angle. The shapes were solved numerically for the v3.1 layout
    /// (FACILITY_CONTRACT §0.3): at least 0.2 m clear of the zones of the trucks parked beside, of fences, posts and the
    /// booth, on paved ground, the cab at most 58° from the trailer. Tests check every move; another layout needs new shapes.
    /// </para>
    /// Yard axes (x east, y south), metres, relative to an origin the caller gives: the parked trailer axle for a place, the
    /// gate for the gate turns. Built once each; sampling does not allocate.
    /// </summary>
    public sealed class FacilityManoeuvre
    {
        /// <summary>From the truck root back to the middle of the trailer's two axles (the model's wheels at 3 m and 4.4 m).</summary>
        public const float AxleBehind = 3.7f;

        /// <summary>From the trailer's axle to the kingpin.</summary>
        public const float AxleToKingpin = AxleBehind + FacilityYardPath.KingpinAhead;

        /// <summary>Spacing of the table, metres of the kingpin's way.</summary>
        public const float Step = 0.05f;

        /// <summary>The largest steering angle of the trailer's wheels in any shape, degrees.</summary>
        public const float MaxAxleDegrees = 38f;

        const int Steps = 960;

        /// <summary>Between a place and the entry lane, cab east: needs 25 m of lane east of the place. The trailer's wheels only roll.</summary>
        public static readonly FacilityManoeuvre BackInWide = new FacilityManoeuvre(
            0, 0, 90, 24.502141,
            new[] { -0.106813, -0.2510039, -0.4376054, -0.6550593, -0.8840116, -0.9811603, -0.9379139, -0.6700191, -0.3561736 },
            null);

        /// <summary>As <see cref="BackInWide"/> in 20 m of lane, with a sharper turn: the fourth ramp, near the east fence.</summary>
        public static readonly FacilityManoeuvre BackInNear = new FacilityManoeuvre(
            0, 0, 90, 22.334311,
            new[] { 0.3701251, 0.3378862, 0.0203983, -0.3178178, -0.6246582, -0.9701658, -0.957737, -0.9618698, -0.95921, -0.9631012, -0.9581931, -0.4775735 },
            null);

        /// <summary>As <see cref="BackInWide"/> in 13.5 m of lane: the fifth ramp, right by the east fence. The trailer's wheels steer along.</summary>
        public static readonly FacilityManoeuvre BackInTight = new FacilityManoeuvre(
            0, 0, 90, 19.170226,
            new[] { 0.5405395, 0.3212009, 0.0876223, -0.0949002, -0.2710729, -0.4405442, -0.628036, -0.7952223, -1.1012365, -0.5518386, -0.5318096 },
            new[] { 0.5207112, 0.5811335, 0.6031866, 0.6418811, 0.6413595, 0.6360576, 0.6482882, 0.6193274, 0.669805, 0.5503337, 0.7748083 });

        /// <summary>From a place forward onto the exit lane, cab west: needs 25 m of lane west of the place.</summary>
        public static readonly FacilityManoeuvre PullOutWide = new FacilityManoeuvre(
            0, 0, 90, 27.540289,
            new[] { -0.2944637, 0.0662326, 0.5584555, 1.0110445, 0.7613362, 0.6761719, 0.3884937, 0.3668962, 0.5081081 },
            new[] { -0.0529825, -0.0501178, -0.0491229, -0.0847176, -0.0898846, -0.1123415, -0.192115, -0.1008515, -0.4273273 });

        /// <summary>As <see cref="PullOutWide"/> in 17 m of lane: the waiting places near the gate. The trailer's wheels steer along.</summary>
        public static readonly FacilityManoeuvre PullOutShort = new FacilityManoeuvre(
            0, 0, 90, 24.131756,
            new[] { -0.5919316, -0.3874332, 0.0268263, 0.3222898, 0.5918486, 0.8732696, 0.6215936, 0.6997527, 0.6443223, 0.3503649, 0.1370624 },
            new[] { -0.1693573, -0.3474951, -0.1965317, -0.418337, -0.3694468, -0.4692268, -0.567348, -0.5065815, -0.5894393, -0.4239287, -0.6873073 });

        /// <summary>From the main road's southbound lane through the gate onto the entry lane; origin: the gate on the entry lane's middle.</summary>
        public static readonly FacilityManoeuvre GateIn = new FacilityManoeuvre(
            -10, -18.411505, 90, 31.080261,
            new[] { -0.2057986, -0.3611839, -0.5040333, -0.6316029, -0.7147434, -0.7361615, -0.6883717, -0.570513, -0.3984351, -0.2178849 },
            null);

        /// <summary>From the exit lane through the gate onto the main road's southbound lane; origin: the gate on the exit lane's middle.</summary>
        public static readonly FacilityManoeuvre GateOut = new FacilityManoeuvre(
            6.252175, 0, 180, 39.193659,
            new[] { -0.8359914, -0.9280354, -0.6251793, -0.4423441, -0.3044812, -0.2154851, -0.1608895, -0.0981743, -0.1167629, -0.1909459 },
            null);

        readonly Vector2[] _axle;
        readonly float[] _angle;
        readonly float[] _cab;
        readonly float[] _bend;

        FacilityManoeuvre(double x, double y, double degrees, double length, double[] cab, double[] steer)
        {
            var xs = new double[Steps + 1];
            var ys = new double[Steps + 1];
            var angles = new double[Steps + 1];
            var cabs = new double[Steps + 1];
            var way = new double[Steps + 1];
            var angle = degrees * Math.PI / 180.0;
            var h = length / Steps;
            for (var i = 0; ; i++)
            {
                xs[i] = x;
                ys[i] = y;
                angles[i] = angle;
                cabs[i] = Spline(cab, i / (double)Steps);
                if (i == Steps)
                    break;

                // The middle of the step: the axle rolls along its wheels, the trailer turns so that the kingpin moves along the cab.
                var c = Spline(cab, (i + 0.5) / Steps);
                var s = steer != null ? Spline(steer, (i + 0.5) / Steps) : 0.0;
                var turn = (Math.Cos(s) * Math.Tan(c) - Math.Sin(s)) / AxleToKingpin;
                var middle = angle + turn * h * 0.5;
                x += Math.Cos(middle + s) * h;
                y += Math.Sin(middle + s) * h;
                angle += turn * h;
                way[i + 1] = way[i] + h * Math.Cos(s) / Math.Cos(c);
            }

            // The same poses, evenly spaced along the kingpin's way: the tractor's speed is the truck's speed.
            Length = (float)way[Steps];
            var count = Mathf.CeilToInt(Length / Step) + 1;
            _axle = new Vector2[count];
            _angle = new float[count];
            _cab = new float[count];
            _bend = new float[count];
            var at = 0;
            for (var i = 0; i < count; i++)
            {
                var d = way[Steps] * i / (count - 1);
                while (at < Steps - 1 && way[at + 1] < d)
                    at++;
                var u = Math.Min(1.0, (d - way[at]) / (way[at + 1] - way[at]));
                _axle[i] = new Vector2((float)(xs[at] + (xs[at + 1] - xs[at]) * u), (float)(ys[at] + (ys[at + 1] - ys[at]) * u));
                _angle[i] = (float)(angles[at] + (angles[at + 1] - angles[at]) * u);
                _cab[i] = (float)(cabs[at] + (cabs[at + 1] - cabs[at]) * u);
            }

            var spacing = Length / (count - 1);
            for (var i = 0; i < count; i++)
            {
                var a = Mathf.Max(0, i - 2);
                var b = Mathf.Min(count - 1, i + 2);
                _bend[i] = Mathf.Abs(_angle[b] + _cab[b] - _angle[a] - _cab[a]) / ((b - a) * spacing);
            }
        }

        /// <summary>The kingpin's way from one end to the other, metres.</summary>
        public float Length { get; }

        /// <summary>
        /// The pose <paramref name="distance"/> along the kingpin's way: the truck root and the trailer's heading, and the cab's
        /// angle from the trailer in radians (positive turns yard +x towards +y).
        /// </summary>
        public void Pose(float distance, out Vector2 root, out Vector2 heading, out float cab)
        {
            Find(distance, out var i, out var u);
            var angle = Mathf.LerpUnclamped(_angle[i], _angle[i + 1], u);
            heading = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            root = Vector2.LerpUnclamped(_axle[i], _axle[i + 1], u) + heading * AxleBehind;
            cab = Mathf.LerpUnclamped(_cab[i], _cab[i + 1], u);
        }

        /// <summary>How sharply the cab turns there: radians per metre of its way.</summary>
        public float Bend(float distance)
        {
            Find(distance, out var i, out var u);
            return Mathf.LerpUnclamped(_bend[i], _bend[i + 1], u);
        }

        void Find(float distance, out int index, out float share)
        {
            var last = _axle.Length - 1;
            var x = Mathf.Clamp01(distance / Length) * last;
            index = Mathf.Min((int)x, last - 1);
            share = x - index;
        }

        /// <summary>A uniform cubic B-spline over 0..1 that starts and ends at zero.</summary>
        static double Spline(double[] c, double t)
        {
            var x = Math.Min(1.0 - 1e-9, Math.Max(0.0, t)) * (c.Length + 3);
            var i = (int)x;
            var u = x - i;
            i--;
            double At(int k) => k < 0 || k >= c.Length ? 0.0 : c[k];
            var v = 1.0 - u;
            return (v * v * v * At(i - 2)
                + (3.0 * u * u * u - 6.0 * u * u + 4.0) * At(i - 1)
                + (-3.0 * u * u * u + 3.0 * u * u + 3.0 * u + 1.0) * At(i)
                + u * u * u * At(i + 1)) / 6.0;
        }
    }
}
