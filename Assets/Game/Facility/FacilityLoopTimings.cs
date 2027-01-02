using System;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Pacing of the truck loop: how long a ramp stays free, the forklift's trips, how often a truck may enter, and how
    /// fast trucks drive (the time of a move comes from its path's length, <see cref="FacilityYardPath"/>). Presentation
    /// pacing only, not economy values. Every duration is at least <see cref="MinSeconds"/>, so a simulation step always
    /// ends.
    /// </summary>
    public sealed class FacilityLoopTimings
    {
        public const float MinSeconds = 0.05f;
        public const float MinSpeed = 0.5f;

        public const float DefaultFreeSeconds = 1.5f;
        public const int DefaultPalletsPerTruck = 5;

        /// <summary>
        /// Pallets a truck takes on top for each active ramp after the two starter ones. Trucks dock one after another, so
        /// with short loads a big yard had one truck at work and the other ramps empty; longer loads overlap: about two to
        /// three at once with five ramps. Only what the yard shows: a delivery's time and reward are the backend's.
        /// </summary>
        public const int DefaultPalletsPerExtraRamp = 3;
        public const float DefaultPickSeconds = 1f;
        public const float DefaultCarrySeconds = 1.8f;
        public const float DefaultDropSeconds = 1f;
        public const float DefaultArrivalGapSeconds = 5f;

        /// <summary>
        /// The visitors of a quiet yard (<see cref="FacilityTruckYard.IsVisitor"/>): how long one stands at its waiting place,
        /// and the least time after one drove in or a truck left before the next drives in.
        /// </summary>
        public const float VisitorStaySeconds = 22f;
        public const float VisitorGapSeconds = 3f;

        /// <summary>
        /// A ramp the player hurries (<see cref="FacilityTruckYard.Hurry"/>): its forklift works this many times as fast, this
        /// long after each tap. Only what the yard shows: no delivery leaves or arrives sooner and nothing is earned.
        /// </summary>
        public const float HurryRate = 3f;
        public const float HurrySeconds = 4f;

        public const float DefaultForwardSpeed = FacilityYardRoutes.DefaultForwardSpeed;
        public const float DefaultReverseSpeed = FacilityYardRoutes.DefaultReverseSpeed;

        public static readonly FacilityLoopTimings Default = new FacilityLoopTimings(
            DefaultFreeSeconds,
            DefaultPalletsPerTruck,
            DefaultPickSeconds,
            DefaultCarrySeconds,
            DefaultDropSeconds,
            DefaultArrivalGapSeconds,
            DefaultForwardSpeed,
            DefaultReverseSpeed);

        public FacilityLoopTimings(
            float freeSeconds,
            int palletsPerTruck,
            float pickSeconds,
            float carrySeconds,
            float dropSeconds,
            float arrivalGapSeconds = DefaultArrivalGapSeconds,
            float forwardSpeed = DefaultForwardSpeed,
            float reverseSpeed = DefaultReverseSpeed,
            int palletsPerExtraRamp = DefaultPalletsPerExtraRamp,
            float readySeconds = 0f)
        {
            if (palletsPerTruck < 1)
                throw new ArgumentOutOfRangeException(nameof(palletsPerTruck));
            if (palletsPerExtraRamp < 0)
                throw new ArgumentOutOfRangeException(nameof(palletsPerExtraRamp));

            FreeSeconds = Seconds(freeSeconds, nameof(freeSeconds));
            PalletsPerTruck = palletsPerTruck;
            PalletsPerExtraRamp = palletsPerExtraRamp;
            PickSeconds = Seconds(pickSeconds, nameof(pickSeconds));
            CarrySeconds = Seconds(carrySeconds, nameof(carrySeconds));
            DropSeconds = Seconds(dropSeconds, nameof(dropSeconds));
            ArrivalGapSeconds = Seconds(arrivalGapSeconds, nameof(arrivalGapSeconds));
            ForwardSpeed = Speed(forwardSpeed, nameof(forwardSpeed));
            ReverseSpeed = Speed(reverseSpeed, nameof(reverseSpeed));
            if (!(readySeconds >= 0f) || float.IsInfinity(readySeconds))
                throw new ArgumentOutOfRangeException(nameof(readySeconds));
            ReadySeconds = readySeconds;
        }

        /// <summary>How long the ramp stays free between two trucks.</summary>
        public float FreeSeconds { get; }

        /// <summary>Forklift trips that fill one truck in a yard with the two starter ramps.</summary>
        public int PalletsPerTruck { get; }

        /// <summary>Forklift trips a truck takes on top for each active ramp after the starter ones.</summary>
        public int PalletsPerExtraRamp { get; }

        public float PickSeconds { get; }

        /// <summary>One way between the pickup point and the truck; the trip back takes as long.</summary>
        public float CarrySeconds { get; }

        public float DropSeconds { get; }

        /// <summary>Least time between two trucks entering the site.</summary>
        public float ArrivalGapSeconds { get; }

        /// <summary>Cruise speed driving forward, metres per second.</summary>
        public float ForwardSpeed { get; }

        /// <summary>Cruise speed reversing, metres per second.</summary>
        public float ReverseSpeed { get; }

        /// <summary>
        /// How long a loaded truck stands at its ramp before it pulls out: the forklift drives back in, the door comes down
        /// behind it and the truck's headlights come on (2 January 2027). None unless the scene asks for it.
        /// </summary>
        public float ReadySeconds { get; }

        /// <summary>The headlights come on this long before a loaded truck pulls out, seconds.</summary>
        public const float LightsBeforeLeaving = 0.9f;

        /// <summary>
        /// Time at the ramp when the forklift waits at the pickup point as the truck docks: every pallet is
        /// picked, carried and dropped, with a trip back between pallets. The last trip back overlaps departure.
        /// </summary>
        public float LoadSeconds => LoadSecondsFor(PalletsPerTruck);

        /// <summary><see cref="LoadSeconds"/> of a truck that takes <paramref name="pallets"/> pallets.</summary>
        public float LoadSecondsFor(int pallets)
        {
            return pallets * (PickSeconds + CarrySeconds + DropSeconds) + (pallets - 1) * CarrySeconds;
        }

        /// <summary>Forklift trips that fill a truck docking while <paramref name="ramps"/> ramps are active.</summary>
        public int PalletsFor(int ramps)
        {
            return PalletsPerTruck + PalletsPerExtraRamp * Math.Max(0, ramps - FacilityTruckYard.DefaultRamps);
        }

        static float Seconds(float value, string name)
        {
            if (!(value >= MinSeconds) || float.IsInfinity(value))
                throw new ArgumentOutOfRangeException(name);

            return value;
        }

        static float Speed(float value, string name)
        {
            if (!(value >= MinSpeed) || float.IsInfinity(value))
                throw new ArgumentOutOfRangeException(name);

            return value;
        }
    }
}
