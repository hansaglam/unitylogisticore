using System;
using System.Collections.Generic;
using Firebase;
using Firebase.Extensions;
using Firebase.Functions;

namespace LogistiCore.Backend
{
    /// <summary>
    /// The facility moment callables (FACILITY_MOMENTS_CONTRACT §3–§4): one read and one command. They have their own
    /// list, like the daily callables, so the shared catalog is not edited.
    /// </summary>
    public static class ClientFacilityMomentCallables
    {
        public const string GetMyFacilityMoments = "getMyFacilityMoments";
        public const string ResolveFacilityMoment = "resolveFacilityMoment";

        public static bool IsRead(string name) => name == GetMyFacilityMoments;
        public static bool IsCommand(string name) => name == ResolveFacilityMoment;
    }

    public enum ClientFacilityMomentType
    {
        Unknown = 0,
        PalletTipped = 1,
        TruckAtGate = 2,
        StaffBreak = 3,
        DoorStuck = 4,
        ForkliftFault = 5
    }

    /// <summary>One active moment as getMyFacilityMoments sent it. Money is minor units as a decimal string.</summary>
    public readonly struct ClientFacilityMoment
    {
        public ClientFacilityMoment(string momentId, ClientFacilityMomentType type, int anchorIndex, DateTime endsAtUtc)
        {
            MomentId = momentId ?? "";
            Type = type;
            AnchorIndex = anchorIndex < 0 ? 0 : anchorIndex;
            EndsAtUtc = endsAtUtc;
        }

        public string MomentId { get; }
        public ClientFacilityMomentType Type { get; }

        /// <summary><c>anchor.index</c>: the ramp (0-based) or the employee in hire order; 0 for the gate.</summary>
        public int AnchorIndex { get; }
        public DateTime EndsAtUtc { get; }
    }

    /// <summary>getMyFacilityMoments' result: the moments to draw (at most <see cref="MaxMoments"/>) and today's count.</summary>
    public sealed class ClientFacilityMoments
    {
        public const int MaxMoments = 3;

        public ClientFacilityMoments(ClientFacilityMoment[] moments, int resolvedToday, int dailyLimit)
        {
            Moments = moments ?? new ClientFacilityMoment[0];
            ResolvedToday = resolvedToday;
            DailyLimit = dailyLimit;
        }

        public ClientFacilityMoment[] Moments { get; }
        public int ResolvedToday { get; }
        public int DailyLimit { get; }
    }

    public static class ClientFacilityMomentParser
    {
        /// <summary>
        /// Strict on the shape, tolerant of unknown fields. A row this client cannot draw (an unknown type, a broken id
        /// or time) is left out; it never invents a moment.
        /// </summary>
        public static bool TryParse(object result, out ClientFacilityMoments moments)
        {
            moments = null;
            if (!ClientValue.TryMap(result, out var map)
                || !ClientValue.TryList(ClientValue.Get(map, "moments"), out var rows)
                || !ClientValue.TryInt(ClientValue.Get(map, "resolvedToday"), out var resolved)
                || !ClientValue.TryInt(ClientValue.Get(map, "dailyLimit"), out var limit))
                return false;

            var list = new List<ClientFacilityMoment>(ClientFacilityMoments.MaxMoments);
            for (var i = 0; i < rows.Count && list.Count < ClientFacilityMoments.MaxMoments; i++)
            {
                if (TryMoment(rows[i], out var moment))
                    list.Add(moment);
            }

            moments = new ClientFacilityMoments(list.ToArray(), resolved, limit);
            return true;
        }

        static bool TryMoment(object raw, out ClientFacilityMoment moment)
        {
            moment = default;
            if (!ClientValue.TryMap(raw, out var row)
                || !ClientValue.TryString(ClientValue.Get(row, "momentId"), out var id)
                || !ClientFacilityMomentRequests.IsMomentId(id)
                || !ClientValue.TryString(ClientValue.Get(row, "type"), out var typeName)
                || !ClientValue.TryString(ClientValue.Get(row, "endsAt"), out var ends)
                || !LogistiCore.Map.MapDeliveryResult.TryTime(ends, out var endsAt)
                || !ClientValue.TryMap(ClientValue.Get(row, "anchor"), out var anchor)
                || !ClientValue.TryInt(ClientValue.Get(anchor, "index"), out var index)
                || index < 0)
                return false;
            var type = TypeOf(typeName);
            if (type == ClientFacilityMomentType.Unknown)
                return false;
            moment = new ClientFacilityMoment(id, type, index, endsAt.UtcDateTime);
            return true;
        }

        public static ClientFacilityMomentType TypeOf(string name)
        {
            switch (name)
            {
                case "pallet_tipped":
                    return ClientFacilityMomentType.PalletTipped;
                case "truck_at_gate":
                    return ClientFacilityMomentType.TruckAtGate;
                case "staff_break":
                    return ClientFacilityMomentType.StaffBreak;
                case "door_stuck":
                    return ClientFacilityMomentType.DoorStuck;
                case "forklift_fault":
                    return ClientFacilityMomentType.ForkliftFault;
                default:
                    return ClientFacilityMomentType.Unknown;
            }
        }

        /// <summary>The paid reward of a resolve receipt for <paramref name="momentId"/>; false when it is not one.</summary>
        public static bool TryReceipt(object result, string momentId, out ClientClaimReward reward)
        {
            reward = default;
            if (!ClientValue.TryMap(result, out var map)
                || !ClientValue.TryString(ClientValue.Get(map, "momentId"), out var id) || id != momentId
                || !ClientValue.TryString(ClientValue.Get(map, "status"), out var status) || status != "resolved"
                || !ClientValue.TryString(ClientValue.Get(map, "currency"), out var currency)
                || !ClientValue.TryInt(ClientValue.Get(map, "scale"), out var scale)
                || !ClientValue.TryInt(ClientValue.Get(map, "rewardXp"), out var rewardXp) || rewardXp < 0)
                return false;
            var minor = ClientValue.Get(map, "rewardMinor") as string ?? "";
            if (!ClientMoney.TryValidate(minor, currency, scale))
                return false;
            ClientValue.TryInt(ClientValue.Get(map, "xp"), out var xp);
            ClientValue.TryInt(ClientValue.Get(map, "level"), out var level);
            reward = new ClientClaimReward(minor, currency, scale, rewardXp, xp, level);
            return true;
        }
    }

    /// <summary>The read is exactly <c>{protocolVersion:1}</c>; the command's payload is exactly <c>{momentId}</c>.</summary>
    public static class ClientFacilityMomentRequests
    {
        const string IdPrefix = "fm-";
        const int MaxDigits = 15;

        /// <summary><c>^fm-[0-9]{1,15}$</c> (contract §4).</summary>
        public static bool IsMomentId(string value)
        {
            if (value == null || value.Length <= IdPrefix.Length || value.Length > IdPrefix.Length + MaxDigits
                || !value.StartsWith(IdPrefix, StringComparison.Ordinal))
                return false;
            for (var i = IdPrefix.Length; i < value.Length; i++)
            {
                if (value[i] < '0' || value[i] > '9')
                    return false;
            }

            return true;
        }

        public static Dictionary<string, object> ReadRequest() => ClientDailyRequests.ReadRequest();

        public static bool TryValidateReadRequest(IReadOnlyDictionary<string, object> request)
        {
            return ClientDailyRequests.TryValidateReadRequest(request);
        }

        public static Dictionary<string, object> ResolveRequest(string idempotencyKey, string momentId)
        {
            return ClientValue.CommandRequest(idempotencyKey, new Dictionary<string, object> { { "momentId", momentId } });
        }

        public static bool TryValidateCommandRequest(string callable, IReadOnlyDictionary<string, object> request)
        {
            return ClientFacilityMomentCallables.IsCommand(callable)
                && request != null
                && request.Count == 3
                && request.TryGetValue("protocolVersion", out var versionRaw)
                && ClientValue.TryInt(versionRaw, out var version)
                && ClientProtocol.IsSupportedVersion(version)
                && request.TryGetValue("idempotencyKey", out var keyRaw)
                && ClientValue.TryString(keyRaw, out var key)
                && ClientValue.IsSafeIdempotencyKey(key)
                && request.TryGetValue("payload", out var payloadRaw)
                && ClientValue.TryMap(payloadRaw, out var payload)
                && payload.Count == 1
                && ClientValue.TryString(ClientValue.Get(payload, "momentId"), out var id)
                && IsMomentId(id);
        }
    }

    public readonly struct ClientFacilityMomentsReadOutcome
    {
        public ClientFacilityMomentsReadOutcome(ClientCallableFault fault, ClientFacilityMoments moments)
        {
            Fault = fault;
            Moments = moments;
        }

        public ClientCallableFault Fault { get; }
        public ClientFacilityMoments Moments { get; }
        public bool Ok => Fault == ClientCallableFault.None && Moments != null;
    }

    /// <summary>
    /// getMyFacilityMoments and resolveFacilityMoment, following <see cref="ClientDailySession"/>: the same gates, one
    /// read and one command in flight, exactly one invoke per call. The command is financial and is never retried here.
    /// </summary>
    public sealed class ClientFacilityMomentSession
    {
        public const string MomentNotActive = "MOMENT_NOT_ACTIVE";
        public const string MomentAlreadyResolved = "MOMENT_ALREADY_RESOLVED";
        public const string MomentDailyLimit = "MOMENT_DAILY_LIMIT";

        ClientReadAsyncInvoker _reader;
        ClientCommandAsyncInvoker _commander;
        bool _reading;
        bool _commanding;

        public int ReadCount { get; private set; }
        public int CommandCount { get; private set; }

        public void SetInvokers(ClientReadAsyncInvoker reader, ClientCommandAsyncInvoker commander)
        {
            _reader = reader;
            _commander = commander;
        }

        public void ReadAsync(ClientBackendStatus status, bool hasUid, Action<ClientFacilityMomentsReadOutcome> completed)
        {
            if (completed == null)
                return;
            var gate = ClientConnectionGate.Inspect(status, hasUid, ClientReadAuthorization.IsApproved(status));
            if (gate == ClientCallableFault.None && _reader == null)
                gate = ClientCallableFault.TransportDisabled;
            if (gate == ClientCallableFault.None && _reading)
                gate = ClientCallableFault.DuplicateInFlight;
            if (gate != ClientCallableFault.None)
            {
                completed(new ClientFacilityMomentsReadOutcome(gate, null));
                return;
            }

            _reading = true;
            ReadCount++;
            try
            {
                _reader(ClientFacilityMomentCallables.GetMyFacilityMoments, ClientFacilityMomentRequests.ReadRequest(), raw =>
                {
                    _reading = false;
                    completed(Parse(raw));
                }, exception =>
                {
                    _reading = false;
                    completed(new ClientFacilityMomentsReadOutcome(ClientCallableFault.ServerUnavailable, null));
                });
            }
            catch (Exception)
            {
                _reading = false;
                completed(new ClientFacilityMomentsReadOutcome(ClientCallableFault.ServerUnavailable, null));
            }
        }

        static ClientFacilityMomentsReadOutcome Parse(object raw)
        {
            if (!ClientEnvelope.TryParse(raw, out var envelope, out var fault))
                return new ClientFacilityMomentsReadOutcome(fault, null);
            ClientServerClock.Observe(envelope.ServerTime);
            return ClientFacilityMomentParser.TryParse(envelope.Result, out var moments)
                ? new ClientFacilityMomentsReadOutcome(ClientCallableFault.None, moments)
                : new ClientFacilityMomentsReadOutcome(ClientCallableFault.MalformedResponse, null);
        }

        /// <summary>Sends one "solve this moment" with a fresh idempotency key: every accepted tap is its own intent.</summary>
        public void ResolveAsync(string momentId, ClientBackendStatus status, bool hasUid, Action<ClientCommandOutcome> completed)
        {
            if (completed == null)
                return;
            var request = ClientFacilityMomentRequests.ResolveRequest(ClientValue.NewIdempotencyKey(), momentId);
            if (!ClientFacilityMomentRequests.TryValidateCommandRequest(ClientFacilityMomentCallables.ResolveFacilityMoment, request))
            {
                completed(Fail(ClientCallableFault.NonRetryableCommand, "INVALID_ARGUMENT"));
                return;
            }

            var gate = ClientConnectionGate.Inspect(status, hasUid, ClientCommandAuthorization.IsApproved(status));
            if (gate == ClientCallableFault.None && _commander == null)
                gate = ClientCallableFault.TransportDisabled;
            if (gate == ClientCallableFault.None && _commanding)
                gate = ClientCallableFault.DuplicateInFlight;
            if (gate != ClientCallableFault.None)
            {
                completed(Fail(gate, ""));
                return;
            }

            _commanding = true;
            CommandCount++;
            try
            {
                _commander(ClientFacilityMomentCallables.ResolveFacilityMoment, request, raw =>
                {
                    _commanding = false;
                    completed(Deliver(raw));
                }, exception =>
                {
                    _commanding = false;
                    completed(Failure(exception));
                });
            }
            catch (Exception exception)
            {
                _commanding = false;
                completed(Failure(exception));
            }
        }

        static ClientCommandOutcome Deliver(object raw)
        {
            if (!ClientEnvelope.TryParse(raw, out var envelope, out var fault))
                return Fail(fault, "");
            ClientServerClock.Observe(envelope.ServerTime);
            return new ClientCommandOutcome(ClientCallableFault.None, envelope, "", 1);
        }

        static ClientCommandOutcome Failure(Exception exception)
        {
            if (exception is AggregateException aggregate)
                exception = aggregate.GetBaseException();
            if (exception is TimeoutException)
                return Fail(ClientCallableFault.Timeout, "");
            var code = ClientSetupFunctionsInvoker.DetailsCode(exception);
            if (code == "LIVE_HOLD")
                return Fail(ClientCallableFault.ConnectionHold, code);
            if (code.Length > 0)
                return Fail(ClientCallableErrors.FromDetailsCode(code), code);

            return Fail(exception is InvalidOperationException ? ClientCallableFault.NetworkUnavailable : ClientCallableFault.ServerUnavailable, "");
        }

        static ClientCommandOutcome Fail(ClientCallableFault fault, string detailsCode)
        {
            return new ClientCommandOutcome(fault, default, detailsCode, 0);
        }
    }

    /// <summary>
    /// Firebase Functions adapters for the moment callables. The read passes ClientReadAuthorization.AllowsLiveReads; the
    /// command stays behind <see cref="ClientCommandAuthorization.AllowsDispatch"/> and answers LIVE_HOLD until the owner
    /// opens live commands (contract §9).
    /// </summary>
    public static class ClientFacilityMomentFunctionsInvoker
    {
        public static void Read(string callable, IReadOnlyDictionary<string, object> payload, Action<object> completed, Action<Exception> failed)
        {
            if (failed == null)
                return;
            if (!ClientFacilityMomentCallables.IsRead(callable) || !ClientFacilityMomentRequests.TryValidateReadRequest(payload))
            {
                failed(new InvalidOperationException("command"));
                return;
            }

            if (!ClientReadAuthorization.AllowsLiveReads(ClientJobsRuntime.Settings, FirebaseClient.Current) || !FirebaseClient.SdkAppReady)
            {
                failed(new InvalidOperationException("hold"));
                return;
            }

            Call(callable, payload, completed, failed);
        }

        public static void Command(string callable, IReadOnlyDictionary<string, object> request, Action<object> completed, Action<Exception> failed)
        {
            if (failed == null)
                return;
            if (!ClientFacilityMomentRequests.TryValidateCommandRequest(callable, request))
            {
                failed(new ClientCommandException("INVALID_ARGUMENT"));
                return;
            }

            if (!ClientCommandAuthorization.AllowsDispatch(callable, ClientJobsRuntime.Settings, FirebaseClient.Current, FirebaseClient.SdkAppReady))
            {
                failed(new ClientCommandException("LIVE_HOLD"));
                return;
            }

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
