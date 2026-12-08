using System;
using System.Collections.Generic;
using LogistiCore.Backend;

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
}
