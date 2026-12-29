using System;
using System.Collections.Generic;
using Firebase;
using Firebase.Extensions;
using Firebase.Functions;

namespace LogistiCore.Backend
{
    public readonly struct ClientCityReadOutcome
    {
        public ClientCityReadOutcome(ClientCallableFault fault, ClientCityState state, string serverTime = "", bool notReady = false)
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
        public ClientCityState State { get; }
        public bool Ok => Fault == ClientCallableFault.None && State != null;
    }

    /// <summary>
    /// getMyCityState, selectHeadquarters and unlockCity (CITY_UNLOCK_CONTRACT §6–§7), following the daily sessions:
    /// the same connection gate, no network without an injected invoker, one read and one command in flight, strict
    /// parsing, exactly one invoke per call. Nothing here retries; both commands are financial or permanent and are
    /// re-sent only by the player.
    /// </summary>
    public sealed class ClientCitySession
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

        public void ReadAsync(ClientBackendStatus status, bool hasUid, Action<ClientCityReadOutcome> completed)
        {
            if (completed == null)
                return;

            var gate = ClientConnectionGate.Inspect(status, hasUid, ClientReadAuthorization.IsApproved(status));
            if (gate != ClientCallableFault.None)
            {
                completed(new ClientCityReadOutcome(gate, null));
                return;
            }

            if (_reader == null)
            {
                completed(new ClientCityReadOutcome(ClientCallableFault.TransportDisabled, null));
                return;
            }

            if (_reading)
            {
                completed(new ClientCityReadOutcome(ClientCallableFault.DuplicateInFlight, null));
                return;
            }

            _reading = true;
            _reads++;
            try
            {
                _reader(ClientCityCallables.GetMyCityState, ClientCityRequests.ReadRequest(), raw =>
                {
                    _reading = false;
                    completed(Parse(raw));
                }, exception =>
                {
                    _reading = false;
                    completed(new ClientCityReadOutcome(ReadFault(exception), null));
                });
            }
            catch (Exception exception)
            {
                _reading = false;
                completed(new ClientCityReadOutcome(ReadFault(exception), null));
            }
        }

        /// <summary>
        /// Sends one selectHeadquarters or unlockCity (§6) for <paramref name="cityId"/> with a fresh idempotency key:
        /// every player tap is its own intent. Never re-sent here; a failure goes back to the player.
        /// </summary>
        public void CommandAsync(
            string callable,
            string cityId,
            ClientBackendStatus status,
            bool hasUid,
            Action<ClientCommandOutcome> completed,
            bool payWithGold = false,
            string adRewardId = "")
        {
            if (completed == null)
                return;
            if (!ClientCityCallables.IsCommand(callable))
            {
                completed(Fail(ClientCallableFault.NonRetryableCommand, ""));
                return;
            }

            var request = ClientValue.CommandRequest(ClientValue.NewIdempotencyKey(), payWithGold ? ClientCityRequests.GoldPayload(cityId)
                : adRewardId.Length > 0 ? ClientCityRequests.AdPayload(cityId, adRewardId)
                : ClientCityRequests.CityPayload(cityId));
            if (!ClientCityRequests.TryValidateCommandRequest(callable, request))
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

        static ClientCityReadOutcome Parse(object raw)
        {
            if (!ClientEnvelope.TryParse(raw, out var envelope, out var fault))
                return new ClientCityReadOutcome(fault, null);
            if (ClientCityParser.IsNotReady(envelope.Result))
                return new ClientCityReadOutcome(ClientCallableFault.ServerUnavailable, null, envelope.ServerTime, true);
            if (!ClientCityParser.TryParseState(envelope.Result, out var state))
                return new ClientCityReadOutcome(ClientCallableFault.MalformedResponse, null);
            return new ClientCityReadOutcome(ClientCallableFault.None, state, envelope.ServerTime);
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
    /// Firebase Functions adapters for the city unlock callables. The read passes ClientReadAuthorization.AllowsLiveReads
    /// (approved local emulator, or Production with both launch switches on; off). The commands stay behind
    /// <see cref="ClientCommandAuthorization.AllowsDispatch"/>, closed while <see cref="ClientLaunchSwitches.LiveCommands"/>
    /// is off, so they fail with LIVE_HOLD until the owner opens live commands. Owner, 22 Dec (a): selectHeadquarters
    /// alone also goes out on the validated local emulator (<see cref="ClientCommandAuthorization.EmulatorFirstRunCallables"/>).
    /// </summary>
    public static class ClientCityFunctionsInvoker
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
            if (!ClientCityCallables.IsRead(callable) || !ClientCityRequests.TryValidateReadRequest(payload))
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
            if (!ClientCityRequests.TryValidateCommandRequest(callable, request))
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
