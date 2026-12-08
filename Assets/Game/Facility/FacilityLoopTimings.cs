using System;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Durations of the truck loop in seconds. Presentation pacing only, not economy values.
    /// Every duration is at least <see cref="MinSeconds"/>, so a simulation step always ends.
    /// </summary>
    public sealed class FacilityLoopTimings
    {
        public const float MinSeconds = 0.05f;

        public const float DefaultFreeSeconds = 1.5f;
        public const float DefaultArriveSeconds = 9f;
        public const float DefaultDepartSeconds = 7f;
        public const int DefaultPalletsPerTruck = 4;
        public const float DefaultPickSeconds = 1f;
        public const float DefaultCarrySeconds = 1.8f;
        public const float DefaultDropSeconds = 1f;

        public static readonly FacilityLoopTimings Default = new FacilityLoopTimings(
            DefaultFreeSeconds,
            DefaultArriveSeconds,
            DefaultDepartSeconds,
            DefaultPalletsPerTruck,
            DefaultPickSeconds,
            DefaultCarrySeconds,
            DefaultDropSeconds);

        public FacilityLoopTimings(
            float freeSeconds,
            float arriveSeconds,
            float departSeconds,
            int palletsPerTruck,
            float pickSeconds,
            float carrySeconds,
            float dropSeconds)
        {
            if (palletsPerTruck < 1)
                throw new ArgumentOutOfRangeException(nameof(palletsPerTruck));

            FreeSeconds = Seconds(freeSeconds, nameof(freeSeconds));
            ArriveSeconds = Seconds(arriveSeconds, nameof(arriveSeconds));
            DepartSeconds = Seconds(departSeconds, nameof(departSeconds));
            PalletsPerTruck = palletsPerTruck;
            PickSeconds = Seconds(pickSeconds, nameof(pickSeconds));
            CarrySeconds = Seconds(carrySeconds, nameof(carrySeconds));
            DropSeconds = Seconds(dropSeconds, nameof(dropSeconds));
        }

        /// <summary>How long the ramp stays free between two trucks.</summary>
        public float FreeSeconds { get; }

        /// <summary>From entering the site to standing at the ramp.</summary>
        public float ArriveSeconds { get; }

        /// <summary>From the ramp to leaving the site.</summary>
        public float DepartSeconds { get; }

        /// <summary>Forklift trips that fill one truck.</summary>
        public int PalletsPerTruck { get; }

        public float PickSeconds { get; }

        /// <summary>One way between the pickup point and the truck; the trip back takes as long.</summary>
        public float CarrySeconds { get; }

        public float DropSeconds { get; }

        /// <summary>
        /// Time at the ramp when the forklift waits at the pickup point as the truck docks: every pallet is
        /// picked, carried and dropped, with a trip back between pallets. The last trip back overlaps departure.
        /// </summary>
        public float LoadSeconds => PalletsPerTruck * (PickSeconds + CarrySeconds + DropSeconds) + (PalletsPerTruck - 1) * CarrySeconds;

        /// <summary>One full loop from a free ramp back to a free ramp.</summary>
        public float CycleSeconds => FreeSeconds + ArriveSeconds + LoadSeconds + DepartSeconds;

        static float Seconds(float value, string name)
        {
            if (!(value >= MinSeconds) || float.IsInfinity(value))
                throw new ArgumentOutOfRangeException(name);

            return value;
        }
    }
}
