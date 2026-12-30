using UnityEngine;

namespace LogistiCore.Opening
{
    /// <summary>The camera at one moment: which point of the road picture it follows, how big, and the planet behind it.</summary>
    struct OpeningScene
    {
        /// <summary>The road-picture point the camera follows, and where it stands on the canvas.</summary>
        public Vector2 Follow;
        public Vector2 Anchor;
        public float RoadScale;
        public float NearScale;
        public Vector2 Planet;
        public float PlanetRadius;

        /// <summary>0 while the name is not there, 1 when the planet has become the name's horizon.</summary>
        public float Naming;

        /// <summary>A road-picture point on the canvas.</summary>
        public Vector2 Place(Vector2 point) => Anchor + (point - Follow) * RoadScale;
    }

    /// <summary>
    /// The plane at one moment. Lengths are planet radii: x right, y up, z towards us; the camera stands
    /// <see cref="OpeningMotion.EyeDistance"/> radii away.
    /// </summary>
    struct OpeningFlight
    {
        public Vector3 At;
        public Vector3 Nose;
        public Vector3 Roof;
        public float HalfLength;
        public float Depth;
        public Vector2 Centre;
        public float Radius;

        /// <summary>The plane's middle on the canvas, and its length there.</summary>
        public Vector2 Point;
        public float Length;

        /// <summary>A point of the plane (nose, up, right wing; half lengths) on the canvas.</summary>
        public Vector2 On(Vector3 local)
        {
            var nose = Nose.normalized;
            var right = Vector3.Cross(nose, Roof).normalized;
            var up = Vector3.Cross(right, nose);
            var p = At + HalfLength * (local.x * nose + local.y * up + local.z * right);
            var s = OpeningMotion.EyeDistance / Mathf.Max(0.25f, OpeningMotion.EyeDistance - p.z);
            return new Vector2(Centre.x + p.x * Radius * s, Centre.y - p.y * Radius * s);
        }
    }

    /// <summary>
    /// When and where everything of the opening is (owner, 30 Dec; the approved preview is docs/design/acilis,
    /// acilis-deneme-9): the truck comes down the L and drives on, turns into light and into a plane, the plane lays a road
    /// round the planet and flies past us, and the name bursts out. Pure arithmetic; canvas lengths are pixels, y down.
    /// </summary>
    static class OpeningMotion
    {
        public const float End = 5.2f;

        /// <summary>From here the picture stands almost still: the game may take the main thread for its first frame.</summary>
        public const float Calm = 4.9f;

        public const float Turning = 0.96f;
        public const float TakeOff = 1.42f;
        public const float Orbiting = 2.24f;
        public const float Leaving = 3.24f;
        public const float Burst = 3.96f;
        public const float EyeDistance = 6f;
        public const float RingTilt = 0.33f;
        public const float RingTiltAtEnd = 0.78f;
        public const float PlaneHalfLength = 0.33f;

        const float RingIncline = 0.36f;
        const float RingRadius = 1.2f;
        const float OrbitRadius = 1.13f;
        const float TopSpeed = 1650f;
        const float SpeedUp = 0.6f;

        static readonly Vector2[] OrbitKeys =
        {
            new Vector2(1.7f, 38f), new Vector2(2.1f, 84f), new Vector2(2.5f, 136f), new Vector2(2.84f, 204f), new Vector2(Leaving, 350f)
        };

        static readonly Vector3[] PassCurve = MakePass();
        static readonly Vector3 LeavingRoof = Bank(Orbit(350f));

        public static float Part(float t, float from, float to) => Mathf.Clamp01((t - from) / (to - from));
        public static float Ease(float t) => t * t * (3f - 2f * t);
        public static float Smooth(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
        public static float EaseOut(float t) => 1f - Mathf.Pow(1f - t, 4f);
        public static float Mix(float a, float b, float t) => a + (b - a) * t;

        /// <summary>Goes a little past 1 and settles.</summary>
        public static float Overshoot(float t, float pull)
        {
            var back = t - 1f;
            return 1f + (pull + 1f) * back * back * back + pull * back * back;
        }

        /// <summary>One canvas unit in pixels.</summary>
        public static float Unit(float width, float height) => Mathf.Min(height / 390f, width / 730f);

        /// <summary>How far the truck is along the road (<see cref="OpeningTruck"/>).</summary>
        public static float Drive(float t)
        {
            var v = Mathf.Max(0f, t - 0.1f);
            return -360f + (v < SpeedUp
                ? TopSpeed * v * v / SpeedUp / 2f + 140f * v * (1f - v / SpeedUp / 2f)
                : TopSpeed * (v - SpeedUp / 2f) + 70f * SpeedUp);
        }

        public static OpeningScene Scene(float t, float width, float height)
        {
            var unit = Unit(width, height);
            var e = Smooth(Part(t, 0.3f, 1.12f));
            var truck = OpeningTruck.Middle(Drive(Mathf.Min(t, TakeOff)));
            var follow = new Vector2(Mix(505f, truck.x + 70f, e), Mix(522f, truck.y - 20f, e));
            var stand = new Vector2(width * Mix(0.5f, 0.47f, e), height * Mix(0.5f, 0.56f, e));
            var near = Mix(0.365f, 0.43f, e) * unit;

            var close = 1f - Smooth(Part(t, TakeOff, Orbiting));
            var radius = height * 0.335f;
            var zoom = Mathf.Exp(2.1f * close);
            var spot = new Vector2(width * 0.5f - radius * 0.42f, height * 0.53f - radius * 0.62f);
            var naming = Smooth(Part(t, Burst - 0.2f, Burst + 0.8f));
            var anchor = new Vector2(Mix(spot.x, stand.x, close), Mix(spot.y, stand.y, close));
            var planet = new Vector2(anchor.x + (width * 0.5f - spot.x) * zoom, anchor.y + (height * 0.53f - spot.y) * zoom);
            return new OpeningScene
            {
                Follow = follow,
                Anchor = anchor,
                NearScale = near,
                RoadScale = near * Mathf.Exp(-3.1f * (1f - close)),
                Naming = naming,
                Planet = new Vector2(Mix(planet.x, width * 0.5f, naming), Mix(planet.y, height * 1.27f, naming)),
                PlanetRadius = Mix(radius * zoom, height * 0.68f, naming)
            };
        }

        /// <summary>
        /// A point of the ring round the planet: 0 left, 90 nearest to us, 180 right, 270 behind.
        /// <paramref name="side"/> goes across the ring's width.
        /// </summary>
        public static Vector3 Ring(float degrees, float side, float tilt)
        {
            var a = degrees * Mathf.Deg2Rad;
            var along = -Mathf.Cos(a) * RingRadius;
            var front = Mathf.Sin(a) * RingRadius;
            var y = -front * Mathf.Sin(RingIncline) + side * Mathf.Cos(RingIncline);
            var z = front * Mathf.Cos(RingIncline) + side * Mathf.Sin(RingIncline);
            return new Vector3(
                along * Mathf.Cos(tilt) - y * Mathf.Sin(tilt),
                along * Mathf.Sin(tilt) + y * Mathf.Cos(tilt),
                z);
        }

        static Vector3 Orbit(float degrees) => Ring(degrees, 0f, RingTilt) * OrbitRadius;

        /// <summary>Where on the ring the plane is: a smooth curve through <see cref="OrbitKeys"/>.</summary>
        public static float OrbitAngle(float t)
        {
            var last = OrbitKeys.Length - 1;
            var i = 0;
            while (i < last - 1 && t > OrbitKeys[i + 1].x)
                i++;
            var from = OrbitKeys[i];
            var to = OrbitKeys[i + 1];
            var span = to.x - from.x;
            var s = Mathf.Clamp01((t - from.x) / span);
            var s2 = s * s;
            var s3 = s2 * s;
            return (2f * s3 - 3f * s2 + 1f) * from.y + (s3 - 2f * s2 + s) * span * OrbitSpeed(i)
                + (3f * s2 - 2f * s3) * to.y + (s3 - s2) * span * OrbitSpeed(i + 1);
        }

        static float OrbitSpeed(int key)
        {
            if (key <= 0)
                return 100f;
            if (key >= OrbitKeys.Length - 1)
                return 250f;
            return (OrbitKeys[key + 1].y - OrbitKeys[key - 1].y) / (OrbitKeys[key + 1].x - OrbitKeys[key - 1].x);
        }

        /// <summary>The plane's roof on the orbit: it leans away from the planet, as in a turn.</summary>
        static Vector3 Bank(Vector3 orbit)
        {
            var outwards = orbit.normalized;
            return new Vector3(outwards.x * 0.62f, outwards.y * 0.62f + 0.7f, outwards.z * 0.62f + 0.1f).normalized;
        }

        static Vector3[] MakePass()
        {
            var from = Orbit(350f);
            var heading = (Orbit(351f) - Orbit(349f)).normalized;
            return new[] { from, from + heading * 1.5f, new Vector3(-0.62f, -0.36f, 4.35f), new Vector3(0.5f, 0.36f, 5.32f) };
        }

        static Vector3 Pass(float u)
        {
            var v = 1f - u;
            return v * v * v * PassCurve[0] + 3f * v * v * u * PassCurve[1] + 3f * v * u * u * PassCurve[2] + u * u * u * PassCurve[3];
        }

        public static OpeningFlight Flight(float t, float width, float height)
        {
            return Flight(t, width, height, Scene(t, width, height));
        }

        public static OpeningFlight Flight(float t, float width, float height, in OpeningScene scene)
        {
            var flight = new OpeningFlight
            {
                Radius = height * 0.335f,
                Centre = new Vector2(width * 0.5f, height * 0.53f),
                HalfLength = PlaneHalfLength
            };

            if (t > Leaving)
            {
                // Out of the orbit, past us.
                var h = (t - Leaving) / (Burst + 0.02f - Leaving);
                var q = Mathf.Pow(Mathf.Min(1.1f, h), 0.98f);
                var e = Smooth(Part(h, 0f, 0.8f));
                flight.At = Pass(q);
                flight.Nose = (Pass(q + 0.01f) - flight.At).normalized;
                flight.Roof = Vector3.LerpUnclamped(LeavingRoof, new Vector3(0.42f, 0.9f, 0.05f).normalized, e).normalized;
            }
            else
            {
                // Lifts off the road, then settles into the orbit.
                var since = t - Turning;
                var middle = OpeningTruck.Middle(Drive(t));
                var pitch = 0.3f * Ease(Part(since, 0.34f, 0.8f));
                middle.y -= 520f * Mathf.Pow(Mathf.Max(0f, since - 0.34f), 1.6f);
                var point = scene.Place(middle);
                var nose0 = new Vector3(0.81f, -0.294f, 0.509f);
                var roof0 = new Vector3(0f, 0.866f, 0.5f);
                var at = new Vector3((point.x - flight.Centre.x) / flight.Radius, (flight.Centre.y - point.y) / flight.Radius, 0f);
                var onRoad = Mathf.Pow(
                    Mathf.Pow(scene.RoadScale * 400f / (1.72f * flight.Radius), 4f) + Mathf.Pow(PlaneHalfLength * 1.02f, 4f), 0.25f);
                var nose = (nose0 * Mathf.Cos(pitch) + roof0 * Mathf.Sin(pitch)).normalized;
                var roof = (roof0 * Mathf.Cos(pitch) - nose0 * Mathf.Sin(pitch)).normalized;

                var e = Smooth(Part(t, TakeOff + 0.02f, 2.16f));
                var angle = OrbitAngle(t);
                var orbit = Orbit(angle);
                var heading = (Orbit(angle + 1f) - Orbit(angle - 1f)).normalized;
                flight.At = Vector3.LerpUnclamped(at, orbit, e);
                flight.Nose = Vector3.LerpUnclamped(nose, heading, e).normalized;
                flight.Roof = Vector3.LerpUnclamped(roof, Bank(orbit), e).normalized;
                flight.HalfLength = Mathf.Exp(Mix(Mathf.Log(onRoad), Mathf.Log(PlaneHalfLength), e));
            }

            var s = EyeDistance / Mathf.Max(0.2f, EyeDistance - flight.At.z);
            flight.Depth = t < TakeOff + 0.5f ? 1f : flight.At.z;
            flight.Point = new Vector2(flight.Centre.x + flight.At.x * flight.Radius * s, flight.Centre.y - flight.At.y * flight.Radius * s);
            flight.Length = 2f * flight.HalfLength * flight.Radius * s;
            return flight;
        }

        /// <summary>The same scattered number for the same index, 0 to 1.</summary>
        public static float Scatter(int index)
        {
            var s = System.Math.Sin(index * 127.1) * 43758.5453;
            return (float)(s - System.Math.Floor(s));
        }
    }
}
