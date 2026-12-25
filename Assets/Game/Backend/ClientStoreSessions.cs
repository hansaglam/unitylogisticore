using System;
using System.Collections.Generic;
using Firebase;
using Firebase.Extensions;
using Firebase.Functions;

namespace LogistiCore.Backend
{
    public readonly struct ClientStoreReadOutcome
    {
        public ClientStoreReadOutcome(ClientCallableFault fault, ClientStoreState state, string serverTime = "", bool notReady = false)
        {
            Fault = fault;
            State = state;
            ServerTime = serverTime ?? "";
            NotReady = notReady;
        }

        /// <summary>The backend answered that the company's economy is not ready yet (§7): read again later, not an error.</summary>
        public bool NotReady { get; }

        public ClientCallableFault Fault { get; }

        /// <summary>The envelope's serverTime.</summary>
        public string ServerTime { get; }

        /// <summary>The parsed state when <see cref="Ok"/>; otherwise null.</summary>
        public ClientStoreState State { get; }
        public bool Ok => Fault == ClientCallableFault.None && State != null;
    }

    /// <summary>
    /// getMyStore and claimStorePurchase (STORE_PURCHASE_CONTRACT §3–§4), following the city sessions: the same
    /// connection gate, no network without an injected invoker, one read and one command in flight, strict parsing,
    /// exactly one invoke per call. Nothing here retries. A claim is sent again only when the store reports the paid
    /// purchase again (COMMAND_CONTRACT, the store exception); that is <c>MapPackPurchase</c>'s to decide, never a timer's.
    /// </summary>
    public sealed class ClientStoreSession
    {
        ClientReadAsyncInvoker _reader;
        ClientCommandAsyncInvoker _commander;
        bool _reading;
        bool _commanding;
        int _reads;
        int _commands;

        public int ReadCount => _reads;
        public int CommandCount => _commands;
        public bool Reading => _reading;
        public bool Commanding => _commanding;
        public bool HasReader => _reader != null;
        public bool HasCommander => _commander != null;

        public void SetInvokers(ClientReadAsyncInvoker reader, ClientCommandAsyncInvoker commander)
        {
            _reader = reader;
            _commander = commander;
        }

        public void ReadAsync(ClientBackendStatus status, bool hasUid, Action<ClientStoreReadOutcome> completed)
        {
            if (completed == null)
                return;

            var gate = ClientConnectionGate.Inspect(status, hasUid, ClientReadAuthorization.IsApproved(status));
            if (gate != ClientCallableFault.None)
            {
                completed(new ClientStoreReadOutcome(gate, null));
                return;
            }

            if (_reader == null)
            {
                completed(new ClientStoreReadOutcome(ClientCallableFault.TransportDisabled, null));
                return;
            }

            if (_reading)
            {
                completed(new ClientStoreReadOutcome(ClientCallableFault.DuplicateInFlight, null));
                return;
            }

            _reading = true;
            _reads++;
            try
            {
                _reader(ClientStoreCallables.GetMyStore, ClientStoreRequests.ReadRequest(), raw =>
                {
                    _reading = false;
                    completed(Parse(raw));
                }, exception =>
                {
                    _reading = false;
                    completed(new ClientStoreReadOutcome(ReadFault(exception), null));
                });
            }
            catch (Exception exception)
            {
                _reading = false;
                completed(new ClientStoreReadOutcome(ReadFault(exception), null));
            }
        }

        /// <summary>
        /// Sends one claimStorePurchase with the store's evidence. <paramref name="idempotencyKey"/> is the caller's: the same
        /// key again asks for the first answer again. The evidence is never logged.
        /// </summary>
        public void ClaimAsync(
            string store,
            string evidence,
            string idempotencyKey,
            ClientBackendStatus status,
            bool hasUid,
            Action<ClientCommandOutcome> completed)
        {
            if (completed == null)
                return;
            const string callable = ClientStoreCallables.ClaimStorePurchase;
            var request = ClientValue.CommandRequest(idempotencyKey, ClientStoreRequests.ClaimPayload(store, evidence));
            if (!ClientStoreRequests.TryValidateCommandRequest(callable, request))
            {
                completed(Fail(ClientCallableFault.NonRetryableCommand, "INVALID_ARGUMENT"));
                return;
            }

            var gate = ClientConnectionGate.Inspect(status, hasUid, ClientCommandAuthorization.IsApproved(status));
            if (gate != ClientCallableFault.None)
            {
                completed(Fail(gate, ""));
                return;
            }

            if (_commander == null)
            {
                completed(Fail(ClientCallableFault.TransportDisabled, ""));
                return;
            }

            if (_commanding)
            {
                completed(Fail(ClientCallableFault.DuplicateInFlight, ""));
                return;
            }

            _commanding = true;
            _commands++;
            try
            {
                _commander(callable, request, raw =>
                {
                    _commanding = false;
                    completed(Deliver(raw));
                }, exception =>
                {
                    _commanding = false;
                    completed(CommandFailure(exception));
                });
            }
            catch (Exception exception)
            {
                _commanding = false;
                completed(CommandFailure(exception));
            }
        }

        static ClientStoreReadOutcome Parse(object raw)
        {
            if (!ClientEnvelope.TryParse(raw, out var envelope, out var fault))
                return new ClientStoreReadOutcome(fault, null);
            if (ClientStoreParser.IsNotReady(envelope.Result))
                return new ClientStoreReadOutcome(ClientCallableFault.ServerUnavailable, null, envelope.ServerTime, true);
            if (!ClientStoreParser.TryParseState(envelope.Result, out var state))
                return new ClientStoreReadOutcome(ClientCallableFault.MalformedResponse, null);
            return new ClientStoreReadOutcome(ClientCallableFault.None, state, envelope.ServerTime);
        }

        static ClientCommandOutcome Deliver(object raw)
        {
            if (!ClientEnvelope.TryParse(raw, out var envelope, out var fault))
                return Fail(fault, "");
            return new ClientCommandOutcome(ClientCallableFault.None, envelope, "", 1);
        }

        static ClientCallableFault ReadFault(Exception exception)
        {
            if (exception is AggregateException aggregate)
                exception = aggregate.GetBaseException();
            if (ClientCallableErrors.IsReadRateLimited(exception))
                return ClientCallableFault.RateLimited;
            // The callable is not there: the store is closed on this backend, not out of reach.
            if (exception is FunctionsException functions
                && (functions.ErrorCode == FunctionsErrorCode.NotFound || functions.ErrorCode == FunctionsErrorCode.Unimplemented))
                return ClientCallableFault.TransportDisabled;
            if (exception is TimeoutException)
                return ClientCallableFault.Timeout;
            if (exception is InvalidOperationException)
                return ClientCallableFault.NetworkUnavailable;
            return ClientCallableFault.ServerUnavailable;
        }

        static ClientCommandOutcome CommandFailure(Exception exception)
        {
            if (exception is AggregateException aggregate)
                exception = aggregate.GetBaseException();
            if (exception is TimeoutException)
                return Fail(ClientCallableFault.Timeout, "");
            if (exception is ClientCommandException command)
            {
                if (command.DetailsCode == "LIVE_HOLD")
                    return Fail(ClientCallableFault.ConnectionHold, command.DetailsCode);
                return Fail(ClientCallableErrors.FromDetailsCode(command.DetailsCode), command.DetailsCode);
            }

            if (exception is InvalidOperationException)
                return Fail(ClientCallableFault.NetworkUnavailable, "");
            // The backend's own refusal keeps its code, so a screen can name the reason; a failure without one never reached it.
            var code = ClientSetupFunctionsInvoker.DetailsCode(exception);
            return Fail(code.Length > 0 ? ClientCallableErrors.FromDetailsCode(code) : ClientCallableFault.ServerUnavailable, code);
        }

        static ClientCommandOutcome Fail(ClientCallableFault fault, string detailsCode)
        {
            return new ClientCommandOutcome(fault, default, detailsCode, 0);
        }
    }

    /// <summary>
    /// Firebase Functions adapters for the store callables. The read passes ClientReadAuthorization.AllowsLiveReads (approved
    /// local emulator, or Production with both launch switches on; off). The claim stays behind
    /// <see cref="ClientCommandAuthorization.AllowsDispatch"/>: LIVE_HOLD until the owner opens live commands, and only the
    /// validated local emulator before that (<see cref="ClientCommandAuthorization.EmulatorPlayCallables"/>).
    /// </summary>
    public static class ClientStoreFunctionsInvoker
    {
        static int _commandDispatchAttempts;
        static int _commandCallAsyncAttempts;

        public static int CommandDispatchAttempts => _commandDispatchAttempts;
        public static int CommandCallAsyncAttempts => _commandCallAsyncAttempts;

        internal static void ResetForTests()
        {
            _commandDispatchAttempts = 0;
            _commandCallAsyncAttempts = 0;
        }

        public static void Read(
            string callable,
            IReadOnlyDictionary<string, object> payload,
            Action<object> completed,
            Action<Exception> failed)
        {
            if (failed == null)
                return;
            if (!ClientStoreCallables.IsRead(callable) || !ClientStoreRequests.TryValidateReadRequest(payload))
            {
                failed(new InvalidOperationException("command"));
                return;
            }

            if (!ClientReadAuthorization.AllowsLiveReads(ClientJobsRuntime.Settings, FirebaseClient.Current)
                || !FirebaseClient.SdkAppReady)
            {
                failed(new InvalidOperationException("hold"));
                return;
            }

            Call(callable, payload, completed, failed);
        }

        public static void Command(
            string callable,
            IReadOnlyDictionary<string, object> request,
            Action<object> completed,
            Action<Exception> failed)
        {
            if (failed == null)
                return;
            _commandDispatchAttempts++;
            if (!ClientStoreRequests.TryValidateCommandRequest(callable, request))
            {
                failed(new ClientCommandException("INVALID_ARGUMENT"));
                return;
            }

            if (!ClientCommandAuthorization.AllowsDispatch(
                    callable,
                    ClientJobsRuntime.Settings,
                    FirebaseClient.Current,
                    FirebaseClient.SdkAppReady))
            {
                failed(new ClientCommandException("LIVE_HOLD"));
                return;
            }

            _commandCallAsyncAttempts++;
            Call(callable, request, completed, failed);
        }

        static void Call(
            string callable,
            IReadOnlyDictionary<string, object> data,
            Action<object> completed,
            Action<Exception> failed)
        {
            try
            {
                var app = FirebaseApp.DefaultInstance;
                if (app == null)
                {
                    failed(new InvalidOperationException("app"));
                    return;
                }

                var functions = FirebaseFunctions.GetInstance(app, ClientProtocol.FunctionsRegion);
                functions.GetHttpsCallable(callable)
                    .CallAsync(data)
                    .ContinueWithOnMainThread(task =>
                    {
                        if (task.IsCanceled)
                        {
                            failed(new TimeoutException());
                            return;
                        }

                        if (task.IsFaulted)
                        {
                            failed(task.Exception != null ? task.Exception.GetBaseException() : new InvalidOperationException("fault"));
                            return;
                        }

                        if (completed != null)
                            completed(task.Result != null ? task.Result.Data : null);
                    });
            }
            catch (Exception exception)
            {
                failed(exception);
            }
        }
    }
}
