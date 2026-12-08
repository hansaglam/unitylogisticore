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
        public const float DefaultPickSeconds = 1f;
        public const float DefaultCarrySeconds = 1.8f;
        public const float DefaultDropSeconds = 1f;
        public const float DefaultArrivalGapSeconds = 5f;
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
            float reverseSpeed = DefaultReverseSpeed)
        {
            if (palletsPerTruck < 1)
                throw new ArgumentOutOfRangeException(nameof(palletsPerTruck));

            FreeSeconds = Seconds(freeSeconds, nameof(freeSeconds));
            PalletsPerTruck = palletsPerTruck;
            PickSeconds = Seconds(pickSeconds, nameof(pickSeconds));
            CarrySeconds = Seconds(carrySeconds, nameof(carrySeconds));
            DropSeconds = Seconds(dropSeconds, nameof(dropSeconds));
            ArrivalGapSeconds = Seconds(arrivalGapSeconds, nameof(arrivalGapSeconds));
            ForwardSpeed = Speed(forwardSpeed, nameof(forwardSpeed));
            ReverseSpeed = Speed(reverseSpeed, nameof(reverseSpeed));
        }

        /// <summary>How long the ramp stays free between two trucks.</summary>
        public float FreeSeconds { get; }

        /// <summary>Forklift trips that fill one truck.</summary>
        public int PalletsPerTruck { get; }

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
        /// Time at the ramp when the forklift waits at the pickup point as the truck docks: every pallet is
        /// picked, carried and dropped, with a trip back between pallets. The last trip back overlaps departure.
        /// </summary>
        public float LoadSeconds => PalletsPerTruck * (PickSeconds + CarrySeconds + DropSeconds) + (PalletsPerTruck - 1) * CarrySeconds;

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
