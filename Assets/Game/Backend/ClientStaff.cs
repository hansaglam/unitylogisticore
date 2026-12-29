using System;
using System.Collections.Generic;
using LogistiCore.UI;

namespace LogistiCore.Backend
{
    /// <summary>
    /// The staff callables (STAFF_CONTRACT §5–§8) and the two offline earnings ones (OFFLINE_EARNINGS_CONTRACT §6–§7),
    /// which staff changes move together. They have their own list, like the daily callables, so the shared catalog is
    /// not edited.
    /// </summary>
    public static class ClientStaffCallables
    {
        public const string GetMyStaff = "getMyStaff";
        public const string GetStaffHiringOptions = "getStaffHiringOptions";
        public const string HireStaff = "hireStaff";
        public const string FireStaff = "fireStaff";
        public const string GetMyOfflineEarnings = "getMyOfflineEarnings";
        public const string ClaimOfflineEarnings = "claimOfflineEarnings";

        public static bool IsRead(string name) => name == GetMyStaff || name == GetStaffHiringOptions || name == GetMyOfflineEarnings;

        public static bool IsCommand(string name) => name == HireStaff || name == FireStaff || name == ClaimOfflineEarnings;
    }

    /// <summary>Payloads carry intent only: never a price, salary, amount, duration or UID.</summary>
    public static class ClientStaffRequests
    {
        const string IdPrefix = "st_";
        const int IdDigits = 24;
        const int MaxLevel = 5;

        public static Dictionary<string, object> HirePayload(string role, int level, int staffSeq)
        {
            return new Dictionary<string, object> { { "role", role }, { "level", level }, { "staffSeq", staffSeq } };
        }

        public static Dictionary<string, object> FirePayload(string staffId, int staffSeq)
        {
            return new Dictionary<string, object> { { "staffId", staffId }, { "staffSeq", staffSeq } };
        }

        public static Dictionary<string, object> ClaimPayload(int claimSeq)
        {
            return new Dictionary<string, object> { { "claimSeq", claimSeq } };
        }

        /// <summary><c>^st_[a-f0-9]{24}$</c> (STAFF_CONTRACT §7).</summary>
        public static bool IsStaffId(string value)
        {
            if (value == null || value.Length != IdPrefix.Length + IdDigits || !value.StartsWith(IdPrefix, StringComparison.Ordinal))
                return false;
            for (var i = IdPrefix.Length; i < value.Length; i++)
            {
                if (!((value[i] >= '0' && value[i] <= '9') || (value[i] >= 'a' && value[i] <= 'f')))
                    return false;
            }

            return true;
        }

        /// <summary>The envelope and the callable's exact payload fields.</summary>
        public static bool TryValidateCommandRequest(string callable, IReadOnlyDictionary<string, object> request)
        {
            if (!ClientStaffCallables.IsCommand(callable)
                || request == null
                || request.Count != 3
                || !request.TryGetValue("protocolVersion", out var versionRaw)
                || !ClientValue.TryInt(versionRaw, out var version)
                || !ClientProtocol.IsSupportedVersion(version)
                || !request.TryGetValue("idempotencyKey", out var keyRaw)
                || !ClientValue.TryString(keyRaw, out var key)
                || !ClientValue.IsSafeIdempotencyKey(key)
                || !request.TryGetValue("payload", out var payloadRaw)
                || !ClientValue.TryMap(payloadRaw, out var payload))
                return false;
            switch (callable)
            {
                case ClientStaffCallables.HireStaff:
                    return payload.Count == 3
                        && ClientValue.TryString(ClientValue.Get(payload, "role"), out var role)
                        && FacilityStaffRoles.NameKey(role).Length > 0
                        && ClientValue.TryInt(ClientValue.Get(payload, "level"), out var level) && level >= 1 && level <= MaxLevel
                        && Seq(ClientValue.Get(payload, "staffSeq"));
                case ClientStaffCallables.FireStaff:
                    return payload.Count == 2
                        && ClientValue.TryString(ClientValue.Get(payload, "staffId"), out var id) && IsStaffId(id)
                        && Seq(ClientValue.Get(payload, "staffSeq"));
                default:
                    return payload.Count == 1 && Seq(ClientValue.Get(payload, "claimSeq"));
            }
        }

        static bool Seq(object value)
        {
            return ClientValue.TryInt(value, out var seq) && seq >= 0;
        }
    }

    /// <summary>
    /// getMyOfflineEarnings as the server sent it. Everything shown is taken from here: the client works out no amount
    /// and no duration. Money is minor units as decimal strings.
    /// </summary>
    public sealed class ClientOfflineEarnings
    {
        public bool Ready;
        public int ClaimSeq;

        /// <summary>Since the last collection (not since the player left the game).</summary>
        public TimeSpan Away;
        public TimeSpan Cap;
        public TimeSpan MinWindow;
        public bool Capped;
        public bool Claimable;
        public string GrossMinor = "";
        public string SalaryMinor = "";

        /// <summary>Earned before the last staff or facility change and frozen then.</summary>
        public string PendingMinor = "";
        public string ClaimableMinor = "";
        public string SalaryPerHour = "";
        public string Currency = "";
        public int Scale;

        /// <summary>The first hire the company can make: its level and price, both the server's. 0 and empty when it named none.</summary>
        public int HireLevel;
        public string HirePriceMinor = "";

        /// <summary>Someone works in the facility: a wage is running.</summary>
        public bool HasStaff => SalaryPerHour.Length > 0 && SalaryPerHour != "0";

        public bool HasPending => PendingMinor.Length > 0 && PendingMinor != "0";
    }

    /// <summary>The server's word on a collection.</summary>
    public readonly struct ClientOfflineReceipt
    {
        public ClientOfflineReceipt(int claimSeq, string amountMinor, string currency, int scale)
        {
            ClaimSeq = claimSeq;
            AmountMinor = amountMinor ?? "";
            Currency = currency ?? "";
            Scale = scale;
        }

        public int ClaimSeq { get; }
        public string AmountMinor { get; }
        public string Currency { get; }
        public int Scale { get; }
    }

    /// <summary>Strict on the fields the client uses, tolerant of unknown ones; nothing is guessed.</summary>
    public static class ClientStaffParser
    {
        static readonly FacilityStaffOption[] NoOptions = new FacilityStaffOption[0];

        /// <summary>True with a null roster: the company, economy or staff is not ready yet.</summary>
        public static bool TryRoster(object staff, object options, out FacilityStaffRoster roster)
        {
            roster = null;
            if (!ClientValue.TryMap(staff, out var map) || !ClientValue.TryMap(options, out var hiring)
                || !ClientValue.TryBool(ClientValue.Get(map, "staffReady"), out var ready)
                || !ClientValue.TryBool(ClientValue.Get(hiring, "staffReady"), out var hiringReady))
                return false;
            if (!ready || !hiringReady)
                return true;
            if (!ClientValue.TryInt(ClientValue.Get(map, "staffSeq"), out var seq) || seq < 0
                || !ClientValue.TryInt(ClientValue.Get(map, "totalHired"), out var hired)
                || !ClientValue.TryInt(ClientValue.Get(map, "maxStaffTotal"), out var most)
                || !Money(map, out var currency, out var scale)
                || !ClientValue.TryMap(ClientValue.Get(map, "totals"), out var totals)
                || !Amount(totals, "salaryPerHour", currency, scale, out var salaries)
                || !ClientValue.TryList(ClientValue.Get(map, "employees"), out var people)
                || !ClientValue.TryList(ClientValue.Get(hiring, "roles"), out var jobs))
                return false;

            var employees = new FacilityStaffEmployee[people.Count];
            for (var i = 0; i < employees.Length; i++)
            {
                if (!ClientValue.TryMap(people[i], out var row)
                    || !ClientValue.TryString(ClientValue.Get(row, "staffId"), out var id) || !ClientStaffRequests.IsStaffId(id)
                    || !ClientValue.TryString(ClientValue.Get(row, "role"), out var role)
                    || !ClientValue.TryInt(ClientValue.Get(row, "level"), out var level)
                    || !Amount(row, "salaryPerHour", currency, scale, out var salary))
                    return false;
                employees[i] = new FacilityStaffEmployee(id, role, level, salary, Effects(row));
            }

            var roles = new FacilityStaffRole[jobs.Count];
            for (var i = 0; i < roles.Length; i++)
            {
                if (!TryRole(jobs[i], currency, scale, out roles[i]))
                    return false;
            }

            roster = new FacilityStaffRoster(employees, roles, hired, most, salaries, seq, currency, scale);
            return true;
        }

        static bool TryRole(object raw, string currency, int scale, out FacilityStaffRole role)
        {
            role = default;
            if (!ClientValue.TryMap(raw, out var map)
                || !ClientValue.TryString(ClientValue.Get(map, "role"), out var name)
                || !ClientValue.TryInt(ClientValue.Get(map, "hired"), out var hired)
                || !ClientValue.TryInt(ClientValue.Get(map, "limit"), out var limit)
                || !ClientValue.TryList(ClientValue.Get(map, "options"), out var rows))
                return false;
            var options = rows.Count == 0 ? NoOptions : new FacilityStaffOption[rows.Count];
            for (var i = 0; i < options.Length; i++)
            {
                if (!ClientValue.TryMap(rows[i], out var row)
                    || !ClientValue.TryInt(ClientValue.Get(row, "level"), out var level)
                    || !ClientValue.TryInt(ClientValue.Get(row, "requiredLevel"), out var required)
                    || !Amount(row, "hirePrice", currency, scale, out var price)
                    || !Amount(row, "salaryPerHour", currency, scale, out var salary)
                    || !ClientValue.TryBool(ClientValue.Get(row, "canHire"), out var can))
                    return false;
                options[i] = new FacilityStaffOption(level, required, price, salary, Effects(row), can, ClientValue.Get(row, "blockedReason") as string);
            }

            role = new FacilityStaffRole(name, hired, limit, options);
            return true;
        }

        static FacilityStaffEffects Effects(System.Collections.IDictionary row)
        {
            if (!ClientValue.TryMap(ClientValue.Get(row, "effects"), out var map))
                return default;
            ClientValue.TryInt(ClientValue.Get(map, "prepLoadsPerHour"), out var prep);
            ClientValue.TryInt(ClientValue.Get(map, "rampLoadsPerHour"), out var ramp);
            ClientValue.TryInt(ClientValue.Get(map, "offlineCapBonus"), out var bonus);
            return new FacilityStaffEffects(prep, ramp, bonus > 0);
        }

        /// <summary>getMyStaff's own total: a warehouse manager already extends the offline time.</summary>
        public static bool TryManager(object staff, out bool manager)
        {
            manager = false;
            return ClientValue.TryMap(staff, out var map)
                && ClientValue.TryMap(ClientValue.Get(map, "totals"), out var totals)
                && ClientValue.TryBool(ClientValue.Get(totals, "offlineCapBonus"), out manager);
        }

        public static bool TryOffline(object result, out ClientOfflineEarnings state)
        {
            state = null;
            if (!ClientValue.TryMap(result, out var map) || !ClientValue.TryBool(ClientValue.Get(map, "offlineReady"), out var ready))
                return false;
            if (!ready)
            {
                state = new ClientOfflineEarnings();
                return true;
            }

            if (!ClientValue.TryInt(ClientValue.Get(map, "claimSeq"), out var seq) || seq < 0
                || !Money(map, out var currency, out var scale)
                || !Span(map, "awayMs", out var away)
                || !Span(map, "capMs", out var cap)
                || !Span(map, "minClaimWindowMs", out var window)
                || !ClientValue.TryBool(ClientValue.Get(map, "capped"), out var capped)
                || !ClientValue.TryBool(ClientValue.Get(map, "claimable"), out var claimable)
                || !ClientValue.TryMap(ClientValue.Get(map, "estimate"), out var estimate)
                || !Amount(estimate, "grossMinor", currency, scale, out var gross)
                || !Amount(estimate, "salaryMinor", currency, scale, out var salary)
                || !Amount(estimate, "pendingMinor", currency, scale, out var pending)
                || !Amount(estimate, "claimableMinor", currency, scale, out var amount)
                || !ClientValue.TryMap(ClientValue.Get(map, "rate"), out var rate)
                || !Amount(rate, "salaryPerHour", currency, scale, out var perHour))
                return false;
            state = new ClientOfflineEarnings
            {
                Ready = true,
                ClaimSeq = seq,
                Away = away,
                Cap = cap,
                MinWindow = window,
                Capped = capped,
                Claimable = claimable,
                GrossMinor = gross,
                SalaryMinor = salary,
                PendingMinor = pending,
                ClaimableMinor = amount,
                SalaryPerHour = perHour,
                Currency = currency,
                Scale = scale
            };
            // Added 27 December; a server without it sends nothing and nothing is said about it.
            if (ClientValue.TryMap(ClientValue.Get(map, "staffHire"), out var hire)
                && ClientValue.TryInt(ClientValue.Get(hire, "requiredLevel"), out var level) && level > 0
                && Amount(hire, "priceMinor", currency, scale, out var price))
            {
                state.HireLevel = level;
                state.HirePriceMinor = price;
            }

            return true;
        }

        public static bool TryReceipt(object result, int claimSeq, out ClientOfflineReceipt receipt)
        {
            receipt = default;
            if (!ClientValue.TryMap(result, out var map)
                || !ClientValue.TryInt(ClientValue.Get(map, "claimSeq"), out var seq) || seq != claimSeq
                || !ClientValue.TryString(ClientValue.Get(map, "status"), out var status) || status != "claimed"
                || !Money(map, out var currency, out var scale)
                || !Amount(map, "amount", currency, scale, out var amount))
                return false;
            receipt = new ClientOfflineReceipt(seq, amount, currency, scale);
            return true;
        }

        /// <summary>Is this the receipt of the hire or dismissal that was sent?</summary>
        public static bool IsStaffReceipt(string callable, object result, string role, int level, string staffId)
        {
            if (!ClientValue.TryMap(result, out var map)
                || !ClientValue.TryString(ClientValue.Get(map, "staffId"), out var id) || !ClientStaffRequests.IsStaffId(id)
                || !ClientValue.TryInt(ClientValue.Get(map, "staffSeq"), out _))
                return false;
            if (callable == ClientStaffCallables.FireStaff)
                return id == staffId && ClientValue.Get(map, "status") as string == "fired";
            return ClientValue.Get(map, "role") as string == role
                && ClientValue.TryInt(ClientValue.Get(map, "level"), out var hired) && hired == level;
        }

        static bool Money(System.Collections.IDictionary map, out string currency, out int scale)
        {
            scale = 0;
            return ClientValue.TryString(ClientValue.Get(map, "currency"), out currency)
                && ClientValue.TryInt(ClientValue.Get(map, "scale"), out scale);
        }

        static bool Amount(System.Collections.IDictionary map, string key, string currency, int scale, out string minor)
        {
            minor = ClientValue.Get(map, key) as string ?? "";
            return ClientMoney.TryValidate(minor, currency, scale);
        }

        static bool Span(System.Collections.IDictionary map, string key, out TimeSpan span)
        {
            span = default;
            var raw = ClientValue.Get(map, key);
            if (!(raw is int || raw is long || raw is double))
                return false;
            var ms = Convert.ToDouble(raw, System.Globalization.CultureInfo.InvariantCulture);
            // Years at most: a longer "time since" is not a real one.
            if (!(ms >= 0d) || ms > 1e12)
                return false;
            span = TimeSpan.FromMilliseconds(ms);
            return true;
        }
    }

    /// <summary>
    /// One caller's staff and offline earnings calls, following <see cref="ClientDailySession"/>: the same connection
    /// gates, one read of a kind and one command in flight, exactly one invoke per call. Nothing here retries; the caller
    /// gives the idempotency key, so a player's second tap after a lost answer can carry the first one's.
    /// </summary>
    public sealed class ClientStaffSession
    {
        readonly HashSet<string> _reading = new HashSet<string>(StringComparer.Ordinal);
        ClientReadAsyncInvoker _reader;
        ClientCommandAsyncInvoker _commander;
        readonly Func<string, IReadOnlyDictionary<string, object>, bool> _valid;
        bool _commanding;

        public ClientStaffSession() : this(ClientStaffRequests.TryValidateCommandRequest)
        {
        }

        /// <summary>The same session for another family of callables (the rewarded ads), with its own payload rule.</summary>
        internal ClientStaffSession(Func<string, IReadOnlyDictionary<string, object>, bool> valid)
        {
            _valid = valid;
        }

        /// <summary>Commands handed to the transport (tests count them).</summary>
        public int CommandCount { get; private set; }

        /// <summary>The game's session; a test gives its own invokers.</summary>
        public static ClientStaffSession Live()
        {
            var session = new ClientStaffSession();
            session.SetInvokers(ClientStaffFunctionsInvoker.Read, ClientStaffFunctionsInvoker.Command);
            return session;
        }

        public void SetInvokers(ClientReadAsyncInvoker reader, ClientCommandAsyncInvoker commander)
        {
            _reader = reader;
            _commander = commander;
        }

        public void ReadAsync(string callable, ClientBackendStatus status, bool hasUid, Action<ClientReadOutcome> completed)
        {
            var gate = ClientConnectionGate.Inspect(status, hasUid, ClientReadAuthorization.IsApproved(status));
            if (gate == ClientCallableFault.None && _reader == null)
                gate = ClientCallableFault.TransportDisabled;
            if (gate == ClientCallableFault.None && !_reading.Add(callable))
                gate = ClientCallableFault.DuplicateInFlight;
            if (gate != ClientCallableFault.None)
            {
                completed(new ClientReadOutcome(gate, default, 0));
                return;
            }

            try
            {
                _reader(callable, ClientFacilityRequests.ReadRequest(), raw =>
                {
                    _reading.Remove(callable);
                    completed(Parse(raw));
                }, exception =>
                {
                    _reading.Remove(callable);
                    completed(new ClientReadOutcome(ReadFault(exception), default, 1));
                });
            }
            catch (Exception exception)
            {
                _reading.Remove(callable);
                completed(new ClientReadOutcome(ReadFault(exception), default, 1));
            }
        }

        public void CommandAsync(
            string callable,
            string idempotencyKey,
            Dictionary<string, object> payload,
            ClientBackendStatus status,
            bool hasUid,
            Action<ClientCommandOutcome> completed)
        {
            var request = ClientValue.CommandRequest(idempotencyKey, payload);
            if (!_valid(callable, request))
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
                _commander(callable, request, raw =>
                {
                    _commanding = false;
                    if (ClientEnvelope.TryParse(raw, out var envelope, out var fault))
                    {
                        ClientServerClock.Observe(envelope.ServerTime);
                        completed(new ClientCommandOutcome(ClientCallableFault.None, envelope, "", 1));
                    }
                    else
                    {
                        completed(Fail(fault, ""));
                    }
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

        /// <summary>Refused before it left the device: nothing can have changed, nothing to look up.</summary>
        public static bool NotSent(ClientCallableFault fault)
        {
            return fault == ClientCallableFault.ConnectionHold
                || fault == ClientCallableFault.Unconfigured
                || fault == ClientCallableFault.Refused
                || fault == ClientCallableFault.TransportDisabled
                || fault == ClientCallableFault.DuplicateInFlight
                || fault == ClientCallableFault.MissingAuth;
        }

        static ClientReadOutcome Parse(object raw)
        {
            if (!ClientEnvelope.TryParse(raw, out var envelope, out var fault))
                return new ClientReadOutcome(fault, default, 1);
            ClientServerClock.Observe(envelope.ServerTime);
            return new ClientReadOutcome(ClientCallableFault.None, envelope, 1);
        }

        static ClientCallableFault ReadFault(Exception exception)
        {
            return ClientCallableErrors.IsReadRateLimited(exception) ? ClientCallableFault.RateLimited : ClientCallableFault.ServerUnavailable;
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
            // INTERNAL says nothing about whether the command was applied: a lost answer like any other.
            if (code.Length > 0 && code != "INTERNAL")
                return Fail(ClientCallableErrors.FromDetailsCode(code), code);
            return Fail(exception is InvalidOperationException ? ClientCallableFault.NetworkUnavailable : ClientCallableFault.ServerUnavailable, "");
        }

        static ClientCommandOutcome Fail(ClientCallableFault fault, string detailsCode)
        {
            return new ClientCommandOutcome(fault, default, detailsCode, 0);
        }
    }

    /// <summary>
    /// Firebase Functions adapters for the staff and offline earnings callables. Reads pass
    /// ClientReadAuthorization.AllowsLiveReads; commands stay behind <see cref="ClientCommandAuthorization.AllowsDispatch"/>
    /// (the local emulator only), so elsewhere they answer LIVE_HOLD until the owner opens live commands.
    /// </summary>
    public static class ClientStaffFunctionsInvoker
    {
        public static void Read(string callable, IReadOnlyDictionary<string, object> payload, Action<object> completed, Action<Exception> failed)
        {
            if (failed == null)
                return;
            if (!ClientStaffCallables.IsRead(callable) || !ClientFacilityRequests.TryValidateReadRequest(payload))
            {
                failed(new InvalidOperationException("command"));
                return;
            }

            if (!ClientReadAuthorization.AllowsLiveReads(ClientJobsRuntime.Settings, FirebaseClient.Current) || !FirebaseClient.SdkAppReady)
            {
                failed(new InvalidOperationException("hold"));
                return;
            }

            ClientFacilityFunctionsInvoker.Call(callable, payload, completed, failed);
        }

        public static void Command(string callable, IReadOnlyDictionary<string, object> request, Action<object> completed, Action<Exception> failed)
        {
            if (failed == null)
                return;
            if (!ClientStaffRequests.TryValidateCommandRequest(callable, request))
            {
                failed(new ClientCommandException("INVALID_ARGUMENT"));
                return;
            }

            if (!ClientCommandAuthorization.AllowsDispatch(callable, ClientJobsRuntime.Settings, FirebaseClient.Current, FirebaseClient.SdkAppReady))
            {
                failed(new ClientCommandException("LIVE_HOLD"));
                return;
            }

            ClientFacilityFunctionsInvoker.Call(callable, request, completed, failed);
        }
    }
}
