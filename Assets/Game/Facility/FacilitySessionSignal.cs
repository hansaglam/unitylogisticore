using System;
using LogistiCore.Map;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Tells the facility when the signed-in session's data may have changed, through the same path that refreshes the
    /// map stores and the top bar after sign-in: Firebase Auth StateChanged → <c>ClientJobsRuntime.NotifyAuth</c> → the
    /// map reads' HandleAuth/SignOut → their <c>Applied</c> events (<see cref="MapCompanyEconomyRead"/>,
    /// <see cref="MapJobsContractsRead"/>, <see cref="MapRoadDeliveriesRead"/>). It only raises a flag; the owner checks
    /// it with <see cref="Consume"/> on its own frame, so nothing runs inside a read callback. Attach in OnEnable and
    /// Detach in OnDisable. <see cref="Consume"/> does not allocate.
    /// </summary>
    public sealed class FacilitySessionSignal
    {
        readonly Action _onApplied;
        bool _attached;
        bool _pending;

        public FacilitySessionSignal()
        {
            _onApplied = OnApplied;
        }

        public bool Attached => _attached;

        /// <summary>True while a change waits for <see cref="Consume"/>.</summary>
        public bool Pending => _pending;

        /// <summary>Starts listening; also marks a change, so the owner checks once on attach (the session may have changed while it was away).</summary>
        public void Attach()
        {
            if (!_attached)
            {
                MapCompanyEconomyRead.Applied += _onApplied;
                MapJobsContractsRead.Applied += _onApplied;
                MapRoadDeliveriesRead.Applied += _onApplied;
                _attached = true;
            }

            _pending = true;
        }

        public void Detach()
        {
            if (!_attached)
                return;
            MapCompanyEconomyRead.Applied -= _onApplied;
            MapJobsContractsRead.Applied -= _onApplied;
            MapRoadDeliveriesRead.Applied -= _onApplied;
            _attached = false;
        }

        /// <summary>Marks a change by hand (tests, or an owner that learns of one another way).</summary>
        public void Raise()
        {
            _pending = true;
        }

        /// <summary>True once per change since the last call.</summary>
        public bool Consume()
        {
            if (!_pending)
                return false;
            _pending = false;
            return true;
        }

        void OnApplied()
        {
            _pending = true;
        }
    }
}
