using System;
using System.Collections.Generic;

namespace LogistiCore.Backend
{
    public readonly struct ClientFacilityReadOutcome
    {
        public ClientFacilityReadOutcome(ClientCallableFault fault, ClientFacilityState state, int invokeCount)
        {
            Fault = fault;
            State = state;
            InvokeCount = invokeCount;
        }

        public ClientCallableFault Fault { get; }
        /// <summary>The parsed state when <see cref="Ok"/>; otherwise null.</summary>
        public ClientFacilityState State { get; }
        public int InvokeCount { get; }
        public bool Ok => Fault == ClientCallableFault.None && State != null;
    }

    /// <summary>
    /// getMyFacilityState session, following <see cref="ClientReadSession"/>: the same connection gate, no
    /// network without an injected invoker, one read in flight, strict envelope and state parsing.
    /// It never retries on its own; callers decide when to read again.
    /// </summary>
    public sealed class ClientFacilityReadSession
    {
        ClientReadAsyncInvoker _invoker;
        bool _inflight;
        int _invokes;

        public int InvokeCount => _invokes;
        public bool InFlight => _inflight;
        public bool HasInvoker => _invoker != null;

        public void SetAsyncInvoker(ClientReadAsyncInvoker invoker)
        {
            _invoker = invoker;
        }

        public void ClearInvoker()
        {
            _invoker = null;
        }

        public void ReadAsync(ClientBackendStatus status, bool hasUid, Action<ClientFacilityReadOutcome> completed)
        {
            if (completed == null)
                return;

            var gate = ClientConnectionGate.Inspect(status, hasUid, ClientReadAuthorization.IsApproved(status));
            if (gate != ClientCallableFault.None)
            {
                completed(new ClientFacilityReadOutcome(gate, null, 0));
                return;
            }

            if (_invoker == null)
            {
                completed(new ClientFacilityReadOutcome(ClientCallableFault.TransportDisabled, null, 0));
                return;
            }

            if (_inflight)
            {
                completed(new ClientFacilityReadOutcome(ClientCallableFault.DuplicateInFlight, null, 0));
                return;
            }

            _inflight = true;
            _invokes++;
            try
            {
                _invoker(ClientFacilityCallables.GetMyFacilityState, ClientFacilityRequests.ReadRequest(), raw =>
                {
                    _inflight = false;
                    completed(Parse(raw));
                }, exception =>
                {
                    _inflight = false;
                    completed(new ClientFacilityReadOutcome(MapException(exception), null, 0));
                });
            }
            catch (Exception exception)
            {
                _inflight = false;
                completed(new ClientFacilityReadOutcome(MapException(exception), null, 0));
            }
        }

        ClientFacilityReadOutcome Parse(object raw)
        {
            if (!ClientEnvelope.TryParse(raw, out var envelope, out var fault))
                return new ClientFacilityReadOutcome(fault, null, 0);
            if (!ClientFacilityParser.TryParseState(envelope, out var state))
                return new ClientFacilityReadOutcome(ClientCallableFault.MalformedResponse, null, 0);
            return new ClientFacilityReadOutcome(ClientCallableFault.None, state, _invokes);
        }

        static ClientCallableFault MapException(Exception exception)
        {
            if (exception is AggregateException aggregate)
                exception = aggregate.GetBaseException();
            if (exception is TimeoutException)
                return ClientCallableFault.Timeout;
            if (exception is InvalidOperationException)
                return ClientCallableFault.NetworkUnavailable;
            return ClientCallableFault.ServerUnavailable;
        }
    }

    /// <summary>
    /// Facility command session, following <see cref="ClientCommandSession"/>: auth-gated, allowlisted payloads,
    /// one command in flight, exactly one invoke per call. Commands are never retried here or anywhere in the
    /// client; a lost response is re-sent only by a user action with the same idempotency key and payload.
    /// </summary>
    public sealed class ClientFacilityCommandSession
    {
        ClientCommandAsyncInvoker _invoker;
        bool _inflight;
        int _invokes;

        public int InvokeCount => _invokes;
        public bool InFlight => _inflight;
        public bool HasInvoker => _invoker != null;

        public void SetAsyncInvoker(ClientCommandAsyncInvoker invoker)
        {
            _invoker = invoker;
        }

        public void ClearInvoker()
        {
            _invoker = null;
        }

        public void ExecuteAsync(
            string callable,
            ClientBackendStatus status,
            bool hasUid,
            IReadOnlyDictionary<string, object> request,
            Action<ClientCommandOutcome> completed)
        {
            if (completed == null)
                return;
            if (!ClientFacilityCallables.IsCommand(callable))
            {
                completed(Fail(ClientCallableFault.NonRetryableCommand, ""));
                return;
            }

            var gate = ClientConnectionGate.Inspect(status, hasUid, ClientCommandAuthorization.IsApproved(status));
            if (gate != ClientCallableFault.None)
            {
                completed(Fail(gate, ""));
                return;
            }

            if (!ClientFacilityRequests.TryValidateCommandRequest(callable, request))
            {
                completed(ClientFacilityRequests.HasUnsupportedProtocol(request)
                    ? Fail(ClientCallableFault.ProtocolMismatch, "UNSUPPORTED_PROTOCOL")
                    : Fail(ClientCallableFault.NonRetryableCommand, "INVALID_ARGUMENT"));
                return;
            }

            if (_invoker == null)
            {
                completed(Fail(ClientCallableFault.TransportDisabled, ""));
                return;
            }

            if (_inflight)
            {
                completed(Fail(ClientCallableFault.DuplicateInFlight, ""));
                return;
            }

            _inflight = true;
            _invokes++;
            try
            {
                _invoker(callable, request, raw =>
                {
                    _inflight = false;
                    completed(Deliver(raw));
                }, exception =>
                {
                    _inflight = false;
                    completed(MapFailure(exception));
                });
            }
            catch (Exception exception)
            {
                _inflight = false;
                completed(MapFailure(exception));
            }
        }

        ClientCommandOutcome Deliver(object raw)
        {
            if (!ClientEnvelope.TryParse(raw, out var envelope, out var fault))
                return Fail(fault, "");
            return new ClientCommandOutcome(ClientCallableFault.None, envelope, "", _invokes);
        }

        static ClientCommandOutcome MapFailure(Exception exception)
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
    /// Whether a failed command may have been applied by the server (the response was lost). Such a command is
    /// shown as unconfirmed and may only be re-sent by the player with the same idempotency key and payload.
    /// </summary>
    public static class ClientFacilityCommandFaults
    {
        public static bool IsUncertain(ClientCallableFault fault)
        {
            return fault == ClientCallableFault.Timeout
                || fault == ClientCallableFault.NetworkUnavailable
                || fault == ClientCallableFault.ServerUnavailable
                || fault == ClientCallableFault.MalformedResponse;
        }
    }
}
