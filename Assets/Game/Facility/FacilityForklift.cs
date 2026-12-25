using System;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// The dock forklift's state machine: for each pallet it picks at the pickup point, carries it to the
    /// truck, drops it in the trailer and drives back. <see cref="FacilityTruckYard"/> advances it inside
    /// its own step, so the two never drift apart. Nothing here allocates after construction.
    /// </summary>
    public sealed class FacilityForklift
    {
        readonly FacilityLoopTimings _timings;
        float _elapsed;
        int _remaining;
        int _delivered;

        public FacilityForklift(FacilityLoopTimings timings)
        {
            _timings = timings ?? throw new ArgumentNullException(nameof(timings));
        }

        /// <summary>Raised after every state change, with the new state.</summary>
        public event Action<FacilityForkliftState> StateChanged;

        public FacilityForkliftState State { get; private set; } = FacilityForkliftState.Idle;

        public float StateElapsed => _elapsed;

        /// <summary>Length of the current state in seconds; 0 while idle.</summary>
        public float StateDuration => DurationOf(State);

        /// <summary>0..1 through the current state; 0 while idle.</summary>
        public float StateProgress
        {
            get
            {
                var duration = StateDuration;
                return duration > 0f ? Mathf.Clamp01(_elapsed / duration) : 0f;
            }
        }

        /// <summary>Pallets set down in the current truck since <see cref="BeginLoading"/>.</summary>
        public int PalletsDelivered => _delivered;

        /// <summary>Pallets of the current truck not picked up yet.</summary>
        public int PalletsRemaining => _remaining;

        /// <summary>True while a pallet is on the forks.</summary>
        public bool IsCarrying => IsCarryingIn(State);

        /// <summary>0..1 through the drop that is under way, else 0.</summary>
        public float DropFraction => State == FacilityForkliftState.Dropping ? StateProgress : 0f;

        /// <summary>How fast it works: 1, or <see cref="FacilityLoopTimings.HurryRate"/> while the player hurries it.</summary>
        internal float Rate { get; set; } = 1f;

        internal float TimeToNextTransition =>
            State == FacilityForkliftState.Idle ? float.PositiveInfinity : Mathf.Max(0f, StateDuration - _elapsed) / Rate;

        /// <summary>
        /// Starts loading <paramref name="pallets"/> pallets into a newly docked truck. The forklift must be
        /// idle or on its way back; on its way back it starts picking once it reaches the pickup point.
        /// </summary>
        public void BeginLoading(int pallets)
        {
            if (pallets < 1)
                throw new ArgumentOutOfRangeException(nameof(pallets));
            if (State != FacilityForkliftState.Idle && State != FacilityForkliftState.Returning)
                throw new InvalidOperationException("The forklift is still loading the previous truck.");

            _remaining = pallets;
            _delivered = 0;
            if (State == FacilityForkliftState.Idle)
                Enter(FacilityForkliftState.Picking);
        }

        /// <summary>Drops what it is doing: idle at the pickup point, its truck gone.</summary>
        internal void Reset()
        {
            _remaining = 0;
            _delivered = 0;
            if (State != FacilityForkliftState.Idle)
                Enter(FacilityForkliftState.Idle);
        }

        internal void Advance(float seconds)
        {
            if (State != FacilityForkliftState.Idle)
                _elapsed += seconds * Rate;
        }

        /// <summary>Leaves the current state once its time is up.</summary>
        internal void CompleteState()
        {
            switch (State)
            {
                case FacilityForkliftState.Picking:
                    Enter(FacilityForkliftState.ToTruck);
                    break;
                case FacilityForkliftState.ToTruck:
                    Enter(FacilityForkliftState.Dropping);
                    break;
                case FacilityForkliftState.Dropping:
                    _delivered++;
                    Enter(FacilityForkliftState.Returning);
                    break;
                case FacilityForkliftState.Returning:
                    Enter(_remaining > 0 ? FacilityForkliftState.Picking : FacilityForkliftState.Idle);
                    break;
            }
        }

        public static bool IsCarryingIn(FacilityForkliftState state)
        {
            return state == FacilityForkliftState.Picking
                || state == FacilityForkliftState.ToTruck
                || state == FacilityForkliftState.Dropping;
        }

        /// <summary>
        /// Where the forklift stands and how high its forks are (0 lowered, 1 raised) for a state and its
        /// progress, between the pickup point and the drop point in the trailer.
        /// </summary>
        public static void Pose(
            FacilityForkliftState state,
            float progress,
            Vector3 pickup,
            Vector3 drop,
            out Vector3 position,
            out float forkLift)
        {
            var t = Mathf.Clamp01(progress);
            switch (state)
            {
                case FacilityForkliftState.Picking:
                    position = pickup;
                    forkLift = t;
                    break;
                case FacilityForkliftState.ToTruck:
                    position = Vector3.Lerp(pickup, drop, SmoothStep(t));
                    forkLift = 1f;
                    break;
                case FacilityForkliftState.Dropping:
                    position = drop;
                    forkLift = 1f - t;
                    break;
                case FacilityForkliftState.Returning:
                    position = Vector3.Lerp(drop, pickup, SmoothStep(t));
                    forkLift = 0f;
                    break;
                default:
                    position = pickup;
                    forkLift = 0f;
                    break;
            }
        }

        /// <summary>How far the mast tilts back while a pallet is carried high, degrees.</summary>
        public const float CarryTiltDegrees = 4f;

        /// <summary>Fraction of the drop after which the pallet is set down in the trailer and leaves the forks.</summary>
        public const float PalletReleaseAt = 0.8f;

        /// <summary>
        /// The forks' motion polish for a state and its progress: <paramref name="forkLift"/> 0 lowered .. 1 raised, eased
        /// in and out with a short wait at each end; <paramref name="tilt"/> the mast's tilt back in degrees (the forks tip up
        /// while carrying); <paramref name="palletShown"/> whether the pallet is on the forks. Picking: forks wait low under
        /// the pallet, then lift it. Carrying: high and tilted back. Dropping: tilt back to level, lower the pallet into the
        /// trailer, then leave it there. Returning: empty and low. Does not allocate.
        /// </summary>
        public static void ForkMotion(FacilityForkliftState state, float progress, out float forkLift, out float tilt, out bool palletShown)
        {
            var t = Mathf.Clamp01(progress);
            switch (state)
            {
                case FacilityForkliftState.Picking:
                    forkLift = SmoothStep(Remap(t, 0.3f, 0.9f));
                    tilt = CarryTiltDegrees * forkLift;
                    palletShown = true;
                    return;
                case FacilityForkliftState.ToTruck:
                    forkLift = 1f;
                    tilt = CarryTiltDegrees;
                    palletShown = true;
                    return;
                case FacilityForkliftState.Dropping:
                    tilt = CarryTiltDegrees * (1f - SmoothStep(Remap(t, 0f, 0.25f)));
                    forkLift = 1f - SmoothStep(Remap(t, 0.15f, 0.75f));
                    palletShown = t < PalletReleaseAt;
                    return;
                default:
                    forkLift = 0f;
                    tilt = 0f;
                    palletShown = false;
                    return;
            }
        }

        static float Remap(float t, float from, float to)
        {
            return to > from ? Mathf.Clamp01((t - from) / (to - from)) : (t >= to ? 1f : 0f);
        }

        static float SmoothStep(float t)
        {
            return t * t * (3f - 2f * t);
        }

        float DurationOf(FacilityForkliftState state)
        {
            switch (state)
            {
                case FacilityForkliftState.Picking:
                    return _timings.PickSeconds;
                case FacilityForkliftState.ToTruck:
                case FacilityForkliftState.Returning:
                    return _timings.CarrySeconds;
                case FacilityForkliftState.Dropping:
                    return _timings.DropSeconds;
                default:
                    return 0f;
            }
        }

        void Enter(FacilityForkliftState state)
        {
            if (state == FacilityForkliftState.Picking)
                _remaining--;

            State = state;
            _elapsed = 0f;
            StateChanged?.Invoke(state);
        }
    }
}
