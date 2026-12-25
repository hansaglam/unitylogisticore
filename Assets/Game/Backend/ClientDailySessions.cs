using System;
using System.Collections.Generic;
using Firebase;
using Firebase.Extensions;
using Firebase.Functions;

namespace LogistiCore.Backend
{
    public readonly struct ClientDailyReadOutcome
    {
        public ClientDailyReadOutcome(ClientCallableFault fault, ClientDailyState state, string serverTime = "")
        {
            Fault = fault;
            State = state;
            ServerTime = serverTime ?? "";
        }

        public ClientCallableFault Fault { get; }

        /// <summary>The envelope's serverTime: the reset countdown starts from it, never from the device clock.</summary>
        public string ServerTime { get; }

        /// <summary>The parsed state when <see cref="Ok"/>; otherwise null.</summary>
        public ClientDailyState State { get; }
        public bool Ok => Fault == ClientCallableFault.None && State != null;
    }

    /// <summary>
    /// getMyDailyState and the two daily claims, following the facility sessions: the same connection gate,
    /// no network without an injected invoker, one read and one command in flight, strict parsing, exactly
    /// one invoke per call. Nothing here retries; claims are financial commands and are re-sent only by the
    /// player.
    /// </summary>
    public sealed class ClientDailySession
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

        public void ReadAsync(ClientBackendStatus status, bool hasUid, Action<ClientDailyReadOutcome> completed)
        {
            if (completed == null)
                return;

            var gate = ClientConnectionGate.Inspect(status, hasUid, ClientReadAuthorization.IsApproved(status));
            if (gate != ClientCallableFault.None)
            {
                completed(new ClientDailyReadOutcome(gate, null));
                return;
            }

            if (_reader == null)
            {
                completed(new ClientDailyReadOutcome(ClientCallableFault.TransportDisabled, null));
                return;
            }

            if (_reading)
            {
                completed(new ClientDailyReadOutcome(ClientCallableFault.DuplicateInFlight, null));
                return;
            }

            _reading = true;
            _reads++;
            try
            {
                _reader(ClientDailyCallables.GetMyDailyState, ClientDailyRequests.ReadRequest(), raw =>
                {
                    _reading = false;
                    completed(Parse(raw));
                }, exception =>
                {
                    _reading = false;
                    completed(new ClientDailyReadOutcome(ReadFault(exception), null));
                });
            }
            catch (Exception exception)
            {
                _reading = false;
                completed(new ClientDailyReadOutcome(ReadFault(exception), null));
            }
        }

        /// <summary>
        /// Sends one claim. The request is built here from today's dayKey (and slot) with a fresh idempotency
        /// key: every player tap is its own intent.
        /// </summary>
        public void ClaimAsync(
            string callable,
            string dayKey,
            string slot,
            ClientBackendStatus status,
            bool hasUid,
            Action<ClientCommandOutcome> completed)
        {
            if (completed == null)
                return;
            if (!ClientDailyCallables.IsCommand(callable))
            {
                completed(Fail(ClientCallableFault.NonRetryableCommand, ""));
                return;
            }

            var payload = callable == ClientDailyCallables.ClaimLoginReward
                ? ClientDailyRequests.LoginPayload(dayKey)
                : ClientDailyRequests.QuestPayload(dayKey, slot);
            var request = ClientValue.CommandRequest(ClientValue.NewIdempotencyKey(), payload);
            if (!ClientDailyRequests.TryValidateCommandRequest(callable, request))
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

        static ClientDailyReadOutcome Parse(object raw)
        {
            if (!ClientEnvelope.TryParse(raw, out var envelope, out var fault))
                return new ClientDailyReadOutcome(fault, null);
            if (!ClientDailyParser.TryParseState(envelope.Result, out var state))
                return new ClientDailyReadOutcome(ClientCallableFault.MalformedResponse, null);
            return new ClientDailyReadOutcome(ClientCallableFault.None, state, envelope.ServerTime);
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
    /// Firebase Functions adapters for the daily callables. The read passes ClientReadAuthorization.AllowsLiveReads (approved local
    /// emulator, or Production with both launch switches on; off). The claims stay behind <see cref="ClientCommandAuthorization.AllowsDispatch"/>, closed while
    /// <see cref="ClientLaunchSwitches.LiveCommands"/> is off, so they fail with LIVE_HOLD until the owner opens live commands.
    /// </summary>
    public static class ClientDailyFunctionsInvoker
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
            if (!ClientDailyCallables.IsRead(callable) || !ClientDailyRequests.TryValidateReadRequest(payload))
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
            if (!ClientDailyRequests.TryValidateCommandRequest(callable, request))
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
