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

        internal float TimeToNextTransition =>
            State == FacilityForkliftState.Idle ? float.PositiveInfinity : Mathf.Max(0f, StateDuration - _elapsed);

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

        internal void Advance(float seconds)
        {
            if (State != FacilityForkliftState.Idle)
                _elapsed += seconds;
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
