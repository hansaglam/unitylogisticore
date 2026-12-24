using System;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// What the forklifts do while the yard is quiet (<see cref="FacilityTruckYard.IsQuiet"/>: signed in and no contract waits
    /// to leave): now and then one brings a pallet out through its open dock door, leaves it on the dock, and fetches it back
    /// in after a while. Scenery only: no truck, no load, no percentage. The ramp stays free for the HUD, because the yard
    /// knows nothing of it.
    /// <list type="bullet">
    /// <item>One forklift at a time, two from <see cref="BusyRamps"/> ramps on; the ramps take turns.</item>
    /// <item>Called off the moment the player's own work turns up or a truck heads for the ramp: the forklift turns round
    /// where it is and takes the pallet back in. That takes at most <see cref="PassSeconds"/>, less than any truck needs to
    /// reach a ramp, so the dock is clear when it docks.</item>
    /// </list>
    /// Way out and way back are the same pass played forwards and backwards, so turning round never jumps. Time moves only
    /// through <see cref="Step"/>; nothing allocates after construction.
    /// </summary>
    public sealed class FacilityPalletErrands
    {
        /// <summary>With this many ramps or more two forklifts work at once.</summary>
        public const int BusyRamps = 4;

        /// <summary>How long a pallet stands on the dock before it is fetched back in, seconds.</summary>
        public const float StandingSeconds = 5f;

        /// <summary>From one forklift setting out to the next, seconds, when one works at a time (half of it when two do).</summary>
        public const float GapSeconds = 22f;

        /// <summary>From the yard going quiet to the first forklift setting out, seconds.</summary>
        public const float FirstSeconds = 1.5f;

        sealed class Errand
        {
            public bool Active;

            /// <summary>Seconds into the way out; it runs backwards on the way back.</summary>
            public float Pass;
            public float Stood;
            public bool Back;
        }

        readonly FacilityLoopTimings _timings;
        readonly Errand[] _errands = new Errand[FacilityTruckYard.MaxRamps];
        float _wait = FirstSeconds;
        int _next;

        public FacilityPalletErrands(FacilityLoopTimings timings)
        {
            _timings = timings ?? throw new ArgumentNullException(nameof(timings));
            for (var i = 0; i < _errands.Length; i++)
                _errands[i] = new Errand();
        }

        /// <summary>One way: pick the pallet up inside, carry it out, set it down on the dock, drive back in.</summary>
        public float PassSeconds => _timings.PickSeconds + _timings.CarrySeconds * 2f + _timings.DropSeconds;

        /// <summary>Forklifts at most out at once with <paramref name="ramps"/> active ramps.</summary>
        public static int MaxAtOnce(int ramps) => ramps >= BusyRamps ? 2 : 1;

        /// <summary>Forklifts out now.</summary>
        public int Count
        {
            get
            {
                var count = 0;
                for (var i = 0; i < _errands.Length; i++)
                {
                    if (_errands[i].Active)
                        count++;
                }

                return count;
            }
        }

        /// <summary>Whether ramp <paramref name="ramp"/>'s forklift is on an errand: its door stays up.</summary>
        public bool IsOut(int ramp) => Valid(ramp) && _errands[ramp].Active;

        /// <summary>Whether the pallet stands on ramp <paramref name="ramp"/>'s dock, off the forks.</summary>
        public bool PalletStands(int ramp)
        {
            return IsOut(ramp) && _errands[ramp].Pass >= _timings.PickSeconds + _timings.CarrySeconds + _timings.DropSeconds * FacilityForklift.PalletReleaseAt;
        }

        /// <summary>What ramp <paramref name="ramp"/>'s forklift does, as the state and progress of the way out (<see cref="FacilityForklift.Pose"/>).</summary>
        public void Pose(int ramp, out FacilityForkliftState state, out float progress)
        {
            var pass = IsOut(ramp) ? _errands[ramp].Pass : 0f;
            if (Within(ref pass, _timings.PickSeconds, out progress))
                state = FacilityForkliftState.Picking;
            else if (Within(ref pass, _timings.CarrySeconds, out progress))
                state = FacilityForkliftState.ToTruck;
            else if (Within(ref pass, _timings.DropSeconds, out progress))
                state = FacilityForkliftState.Dropping;
            else
            {
                Within(ref pass, _timings.CarrySeconds, out progress);
                state = FacilityForkliftState.Returning;
            }
        }

        /// <summary>
        /// Advances the errands by <paramref name="deltaSeconds"/> after the yard's own step. A new one starts only at a free
        /// ramp of a quiet yard.
        /// </summary>
        public void Step(float deltaSeconds, FacilityTruckYard yard)
        {
            if (yard == null || !(deltaSeconds > 0f))
                return;

            var count = Count;
            _wait -= deltaSeconds;
            if (count == 0 && _wait > 0f)
                return;

            var quiet = yard.IsQuiet;
            if (!quiet)
                _wait = Mathf.Max(_wait, FirstSeconds);
            for (var r = 0; r < _errands.Length && count > 0; r++)
            {
                if (!_errands[r].Active)
                    continue;
                // The yard's own loading always has the forklift.
                if (yard.RampForklift(r).State != FacilityForkliftState.Idle)
                    _errands[r].Active = false;
                else
                    Advance(_errands[r], deltaSeconds, quiet && Free(yard, r));
            }

            if (quiet && _wait <= 0f && Count < MaxAtOnce(yard.RampCount))
                Begin(yard);
        }

        void Begin(FacilityTruckYard yard)
        {
            for (var i = 0; i < yard.RampCount; i++)
            {
                var ramp = (_next + i) % yard.RampCount;
                if (_errands[ramp].Active || !Free(yard, ramp))
                    continue;
                var errand = _errands[ramp];
                errand.Active = true;
                errand.Pass = 0f;
                errand.Stood = 0f;
                errand.Back = false;
                _next = ramp + 1;
                _wait = GapSeconds / MaxAtOnce(yard.RampCount);
                return;
            }
        }

        void Advance(Errand errand, float seconds, bool wanted)
        {
            if (!wanted)
                errand.Back = true;
            if (!errand.Back)
            {
                errand.Pass += seconds;
                if (errand.Pass < PassSeconds)
                    return;
                seconds = errand.Pass - PassSeconds;
                errand.Pass = PassSeconds;
                errand.Stood += seconds;
                if (errand.Stood < StandingSeconds)
                    return;
                seconds = errand.Stood - StandingSeconds;
                errand.Back = true;
            }

            errand.Pass -= seconds;
            if (errand.Pass <= 0f)
                errand.Active = false;
        }

        static bool Free(FacilityTruckYard yard, int ramp)
        {
            return ramp < yard.RampCount && yard.RampTruck(ramp) < 0 && yard.RampForklift(ramp).State == FacilityForkliftState.Idle;
        }

        static bool Within(ref float pass, float seconds, out float progress)
        {
            progress = Mathf.Clamp01(pass / seconds);
            if (pass < seconds)
                return true;
            pass -= seconds;
            return false;
        }

        static bool Valid(int ramp) => ramp >= 0 && ramp < FacilityTruckYard.MaxRamps;
    }
}
