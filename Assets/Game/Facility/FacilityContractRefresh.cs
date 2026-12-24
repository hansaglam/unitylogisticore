using System;

namespace LogistiCore.Facility
{
    /// <summary>
    /// When the Facility asks the backend reads for fresh contracts: on request (entering the Facility, a truck
    /// leaving) once at least <see cref="MinGapSeconds"/> have passed since the last refresh, and every
    /// <see cref="IntervalSeconds"/> regardless. Plain C#, driven by <see cref="Tick"/>; it only calls the
    /// refresh action, which must be a read (never a command), and never retries on its own.
    /// <see cref="Tick"/> does not allocate.
    /// </summary>
    public sealed class FacilityContractRefresh
    {
        public const float DefaultIntervalSeconds = 45f;
        public const float DefaultMinGapSeconds = 5f;

        readonly Action _refresh;
        float _sinceLast;
        bool _pending;
        int _count;

        public FacilityContractRefresh(Action refresh)
            : this(DefaultIntervalSeconds, DefaultMinGapSeconds, refresh)
        {
        }

        public FacilityContractRefresh(float intervalSeconds, float minGapSeconds, Action refresh)
        {
            if (!(minGapSeconds > 0f) || float.IsInfinity(minGapSeconds))
                throw new ArgumentOutOfRangeException(nameof(minGapSeconds));
            if (!(intervalSeconds >= minGapSeconds) || float.IsInfinity(intervalSeconds))
                throw new ArgumentOutOfRangeException(nameof(intervalSeconds));

            _refresh = refresh ?? throw new ArgumentNullException(nameof(refresh));
            IntervalSeconds = intervalSeconds;
            MinGapSeconds = minGapSeconds;
            // A request before the first refresh is served on the next tick.
            _sinceLast = minGapSeconds;
        }

        public float IntervalSeconds { get; }

        public float MinGapSeconds { get; }

        /// <summary>Refreshes asked for so far.</summary>
        public int RefreshCount => _count;

        /// <summary>True while a request waits for the minimum gap.</summary>
        public bool Pending => _pending;

        public float SecondsSinceLast => _sinceLast;

        /// <summary>Seconds until the next refresh, as far as is known now.</summary>
        public float SecondsToNext => Math.Max(0f, (_pending ? MinGapSeconds : IntervalSeconds) - _sinceLast);

        /// <summary>Asks for a refresh as soon as the minimum gap allows. Repeated requests merge into one.</summary>
        public void RequestSoon()
        {
            _pending = true;
        }

        /// <summary>Advances the clock and refreshes when due. Negative, NaN and infinite steps are ignored.</summary>
        public void Tick(float deltaSeconds)
        {
            if (deltaSeconds > 0f && !float.IsInfinity(deltaSeconds))
            {
                _sinceLast += deltaSeconds;
                if (_sinceLast > IntervalSeconds)
                    _sinceLast = IntervalSeconds;
            }

            if ((_pending && _sinceLast >= MinGapSeconds) || _sinceLast >= IntervalSeconds)
                Fire();
        }

        void Fire()
        {
            _pending = false;
            _sinceLast = 0f;
            _count++;
            _refresh();
        }
    }
}
