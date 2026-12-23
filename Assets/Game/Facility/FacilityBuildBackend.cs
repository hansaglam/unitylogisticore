using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Map;

namespace LogistiCore.Facility
{
    /// <summary>
    /// What <see cref="FacilityBuildController"/> needs from the backend: one facility read and one command
    /// call. Each call must invoke the transport at most once and report exactly once; it must never retry.
    /// Tests pass a fake; the scene uses <see cref="FacilityLiveBuildBackend"/>.
    /// </summary>
    public interface IFacilityBuildBackend
    {
        void ReadState(Action<ClientFacilityReadOutcome> completed);

        void Execute(string callable, IReadOnlyDictionary<string, object> request, Action<ClientCommandOutcome> completed);
    }

    /// <summary>
    /// The facility sessions wired to Firebase Functions. Reads go to the approved local emulator only;
    /// commands stay on LIVE_HOLD until live commands are opened (see <see cref="ClientFacilityFunctionsInvoker"/>).
    /// The connection status and the signed-in check are taken fresh on every call.
    /// </summary>
    public sealed class FacilityLiveBuildBackend : IFacilityBuildBackend
    {
        readonly ClientFacilityReadSession _reads = new ClientFacilityReadSession();
        readonly ClientFacilityCommandSession _commands = new ClientFacilityCommandSession();

        public FacilityLiveBuildBackend()
        {
            _reads.SetAsyncInvoker(ClientFacilityFunctionsInvoker.Read);
            _commands.SetAsyncInvoker(ClientFacilityFunctionsInvoker.Command);
        }

        public void ReadState(Action<ClientFacilityReadOutcome> completed)
        {
            _reads.ReadAsync(
                ClientFacilityFunctionsInvoker.CurrentStatus,
                ClientFacilityFunctionsInvoker.HasSignedInUser(),
                completed);
        }

        public void Execute(string callable, IReadOnlyDictionary<string, object> request, Action<ClientCommandOutcome> completed)
        {
            _commands.ExecuteAsync(
                callable,
                ClientFacilityFunctionsInvoker.CurrentStatus,
                ClientFacilityFunctionsInvoker.HasSignedInUser(),
                request,
                completed);
        }
    }

    /// <summary>
    /// Picks the build backend on its first call: the live sessions when a session is ready
    /// (<see cref="ClientFacilityFunctionsInvoker.SessionReady"/>: approved emulator, SDK ready, signed in), else the
    /// local <see cref="FacilityDemoBuildBackend"/>. The choice then stays until <see cref="Rebind"/> finds that the
    /// session changed (signed in after the demo was chosen, or signed out); the caller then drops everything it read
    /// through the old backend (<see cref="FacilityBuildController.RebindBackend"/>), so a facility never mixes demo and
    /// server state. Live commands stay on LIVE_HOLD as before.
    /// </summary>
    public sealed class FacilitySessionBuildBackend : IFacilityBuildBackend
    {
        readonly Func<bool> _sessionReady;
        readonly Func<IFacilityBuildBackend> _live;
        readonly Func<IFacilityBuildBackend> _demo;
        IFacilityBuildBackend _chosen;
        bool _chosenWithSession;

        public FacilitySessionBuildBackend()
            : this(ClientFacilityFunctionsInvoker.SessionReady, () => new FacilityLiveBuildBackend(), () => new FacilityDemoBuildBackend())
        {
        }

        public FacilitySessionBuildBackend(Func<bool> sessionReady, Func<IFacilityBuildBackend> live, Func<IFacilityBuildBackend> demo)
        {
            _sessionReady = sessionReady ?? throw new ArgumentNullException(nameof(sessionReady));
            _live = live ?? throw new ArgumentNullException(nameof(live));
            _demo = demo ?? throw new ArgumentNullException(nameof(demo));
        }

        /// <summary>True when the demo backend is (or, before the first call, would be) used.</summary>
        public bool IsDemo => _chosen != null ? _chosen is FacilityDemoBuildBackend : !SafeSessionReady();

        /// <summary>The backend in use; null before the first call.</summary>
        public IFacilityBuildBackend Chosen => _chosen;

        public void ReadState(Action<ClientFacilityReadOutcome> completed)
        {
            var backend = Choose();
            var generation = MapFacilityWarehouseRead.Generation;
            backend.ReadState(outcome =>
            {
                MapFacilityWarehouseRead.Take(outcome, backend is FacilityDemoBuildBackend, generation);
                completed?.Invoke(outcome);
            });
        }

        public void Execute(string callable, IReadOnlyDictionary<string, object> request, Action<ClientCommandOutcome> completed)
        {
            Choose().Execute(callable, request, completed);
        }

        /// <summary>
        /// Checks the session again: when its readiness differs from when the backend was chosen, forgets the choice so
        /// the next call picks anew, and returns true. False before the first call or when nothing changed. It never
        /// calls a backend.
        /// </summary>
        public bool Rebind()
        {
            if (_chosen == null || SafeSessionReady() == _chosenWithSession)
                return false;
            _chosen = null;
            return true;
        }

        IFacilityBuildBackend Choose()
        {
            if (_chosen == null)
            {
                _chosenWithSession = SafeSessionReady();
                _chosen = (_chosenWithSession ? _live() : null) ?? _demo();
            }

            return _chosen;
        }

        bool SafeSessionReady()
        {
            try
            {
                return _sessionReady();
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
