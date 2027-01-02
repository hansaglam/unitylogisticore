using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;

namespace LogistiCore.Backend
{
    /// <summary>
    /// The first-setup callables (owner, 22 Dec, second round): the reads that tell how far a player's company is set
    /// up, and the commands that set it up (IDENTITY_CONTRACT, COMPANY_CONTRACT, ECONOMY_CONTRACT, FLEET_CONTRACT,
    /// FACILITY_CONTRACT). selectHeadquarters stays with the city commands (<see cref="ClientCityCallables"/>).
    /// </summary>
    public static class ClientSetupCallables
    {
        /// <summary>
        /// The four reads of every start in one answer (GAME_DOOR_CONTRACT §3): the identity, the company and, once it has an
        /// economy, the fleet and the facility. A read on the backend (payload <c>{protocolVersion}</c> only; safe to repeat).
        /// </summary>
        public const string GetMyStart = "getMyStart";
        public const string GetMyCompanyState = ClientCallableCatalog.GetMyCompanyState;
        public const string GetMyFleetState = ClientCallableCatalog.GetMyFleetState;
        public const string GetMyFacilityState = ClientFacilityCallables.GetMyFacilityState;

        public const string CreateCompany = ClientCallableCatalog.CreateCompany;
        public const string InitializeCompanyEconomy = ClientCallableCatalog.InitializeCompanyEconomy;
        public const string ProvisionCompanyStarterFleet = ClientCallableCatalog.ProvisionCompanyStarterFleet;
        public const string ProvisionCompanyStarterFacility = ClientFacilityCallables.ProvisionCompanyStarterFacility;

        /// <summary>COMPANY_CONTRACT "renameCompany" (2 Jan 2027): once free, then for LGC. Not a setup step; same payload as createCompany.</summary>
        public const string RenameCompany = "renameCompany";

        /// <summary>FLEET_CONTRACT "İkinci tır hediyesi" (2 Jan 2027): the second truck with its driver, once, from the server's level. Empty payload.</summary>
        public const string ClaimTeamGift = "claimTeamGift";

        public static bool IsRead(string name)
        {
            return name == GetMyStart
                || name == GetMyCompanyState
                || name == GetMyFleetState
                || name == GetMyFacilityState;
        }

        public static bool IsCommand(string name)
        {
            return name == CreateCompany
                || name == InitializeCompanyEconomy
                || name == ProvisionCompanyStarterFleet
                || name == ProvisionCompanyStarterFacility
                || name == RenameCompany
                || name == ClaimTeamGift;
        }

        /// <summary>The two commands that carry a name.</summary>
        internal static bool CarriesName(string name) => name == CreateCompany || name == RenameCompany;
    }

    /// <summary>
    /// Requests for <see cref="ClientSetupCallables"/>. createCompany carries <c>{name}</c> only; the other three
    /// commands an empty payload (the backend picks its own catalog versions). The client only trims the name; the
    /// server normalizes and validates it (COMPANY_CONTRACT: 3–20 letters, digits and spaces, a word filter).
    /// </summary>
    public static class ClientSetupRequests
    {
        /// <summary>COMPANY_CONTRACT: the raw name the backend reads at most (UTF-8 bytes); longer is never sent.</summary>
        public const int MaxNameBytes = 512;

        public static Dictionary<string, object> ReadRequest()
        {
            return ClientValue.ReadRequest();
        }

        /// <summary>The name as sent: surrounding white space removed, nothing else changed.</summary>
        public static string TrimName(string raw)
        {
            return (raw ?? "").Trim();
        }

        public static Dictionary<string, object> Payload(string callable, string name)
        {
            var payload = new Dictionary<string, object>();
            if (ClientSetupCallables.CarriesName(callable))
                payload["name"] = TrimName(name);
            return payload;
        }

        public static Dictionary<string, object> CommandRequest(string callable, string idempotencyKey, string name)
        {
            return ClientValue.CommandRequest(idempotencyKey, Payload(callable, name));
        }

        public static bool TryValidateReadRequest(IReadOnlyDictionary<string, object> request)
        {
            return request != null
                && request.Count == 1
                && request.TryGetValue("protocolVersion", out var raw)
                && ClientValue.TryInt(raw, out var version)
                && ClientProtocol.IsSupportedVersion(version);
        }

        public static bool TryValidateCommandRequest(string callable, IReadOnlyDictionary<string, object> request)
        {
            if (!ClientSetupCallables.IsCommand(callable) || request == null || request.Count != 3)
                return false;
            if (!request.TryGetValue("protocolVersion", out var versionRaw)
                || !ClientValue.TryInt(versionRaw, out var version)
                || !ClientProtocol.IsSupportedVersion(version))
                return false;
            if (!request.TryGetValue("idempotencyKey", out var keyRaw)
                || !ClientValue.TryString(keyRaw, out var key)
                || !ClientValue.IsSafeIdempotencyKey(key))
                return false;
            if (!request.TryGetValue("payload", out var payloadRaw) || !ClientValue.TryMap(payloadRaw, out IDictionary payload))
                return false;
            if (!ClientSetupCallables.CarriesName(callable))
                return payload.Count == 0;
            return payload.Count == 1
                && ClientValue.TryString(ClientValue.Get(payload, "name"), out var name)
                && Encoding.UTF8.GetByteCount(name) <= MaxNameBytes;
        }
    }

    /// <summary>The setup facts a read gives (only what first setup needs), from the backend's own flags.</summary>
    public static class ClientSetupParser
    {
        /// <summary>
        /// getMyStart taken apart: each part is the result of its own read. The fleet and the facility are null while there is no
        /// company with an economy; the identity and the company are always there.
        /// </summary>
        public static bool TryStart(object result, out object company, out object fleet, out object facility)
        {
            company = null;
            fleet = null;
            facility = null;
            if (!ClientValue.TryMap(result, out var map) || !ClientReadParser.TryIdentity(ClientValue.Get(map, "identity"), out _))
                return false;
            company = ClientValue.Get(map, "company");
            fleet = ClientValue.Get(map, "fleet");
            facility = ClientValue.Get(map, "facility");
            return company != null;
        }

        /// <summary>getMyCompanyState: whether a company exists, its name and whether its economy is ready.</summary>
        public static bool TryCompany(object result, out bool hasCompany, out bool economyReady, out string name)
        {
            hasCompany = false;
            economyReady = false;
            name = "";
            if (!ClientReadParser.TryCompany(result, out var company))
                return false;
            hasCompany = company.HasCompany;
            economyReady = company.HasCompany && company.EconomyReady;
            name = company.Name;
            return true;
        }

        /// <summary>
        /// A ready flag (<c>starterFleetReady</c> on getMyFleetState, <c>facilityReady</c> on getMyFacilityState) with
        /// the company flags it depends on. Only the flags are read: the rest of the state is its screen's business.
        /// </summary>
        public static bool TryReadyFlag(object result, string flag, out bool ready)
        {
            ready = false;
            if (!ClientValue.TryMap(result, out var map))
                return false;
            if (!ClientValue.TryBool(ClientValue.Get(map, "hasCompany"), out var hasCompany))
                return false;
            var economyReady = false;
            if (map.Contains("economyReady") && !ClientValue.TryBool(ClientValue.Get(map, "economyReady"), out economyReady))
                return false;
            var flagged = false;
            if (map.Contains(flag) && !ClientValue.TryBool(ClientValue.Get(map, flag), out flagged))
                return false;
            if (flagged && !(hasCompany && economyReady))
                return false;
            ready = flagged;
            return true;
        }
    }

    public readonly struct ClientSetupReadOutcome
    {
        public ClientSetupReadOutcome(ClientCallableFault fault, ClientEnvelope envelope)
        {
            Fault = fault;
            Envelope = envelope;
        }

        public ClientCallableFault Fault { get; }
        public ClientEnvelope Envelope { get; }
        public bool Ok => Fault == ClientCallableFault.None;
    }

    /// <summary>
    /// The first-setup reads and commands, following <see cref="ClientCitySession"/>: the same connection gate, no
    /// network without an injected invoker, one read and one command in flight, exactly one invoke per call. Nothing
    /// here retries. The caller gives the idempotency key, so the player's "try again" re-sends the same intent with
    /// the same key (the backend answers a replay with the first result, COMMAND_CONTRACT); a different intent (a new
    /// name) gets a new key.
    /// </summary>
    public sealed class ClientCompanySetupSession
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

        public void SetInvokers(ClientReadAsyncInvoker reader, ClientCommandAsyncInvoker commander)
        {
            _reader = reader;
            _commander = commander;
        }

        public void ReadAsync(string callable, ClientBackendStatus status, bool hasUid, Action<ClientSetupReadOutcome> completed)
        {
            if (completed == null)
                return;
            if (!ClientSetupCallables.IsRead(callable))
            {
                completed(new ClientSetupReadOutcome(ClientCallableFault.NonRetryableCommand, default));
                return;
            }

            var gate = ClientConnectionGate.Inspect(status, hasUid, ClientReadAuthorization.IsApproved(status));
            if (gate != ClientCallableFault.None)
            {
                completed(new ClientSetupReadOutcome(gate, default));
                return;
            }

            if (_reader == null)
            {
                completed(new ClientSetupReadOutcome(ClientCallableFault.TransportDisabled, default));
                return;
            }

            if (_reading)
            {
                completed(new ClientSetupReadOutcome(ClientCallableFault.DuplicateInFlight, default));
                return;
            }

            _reading = true;
            _reads++;
            try
            {
                _reader(callable, ClientSetupRequests.ReadRequest(), raw =>
                {
                    _reading = false;
                    completed(ParseRead(raw));
                }, exception =>
                {
                    _reading = false;
                    completed(new ClientSetupReadOutcome(ReadFault(exception), default));
                });
            }
            catch (Exception exception)
            {
                _reading = false;
                completed(new ClientSetupReadOutcome(ReadFault(exception), default));
            }
        }

        /// <summary>Sends one setup command with <paramref name="idempotencyKey"/>. Never re-sent here.</summary>
        public void CommandAsync(
            string callable,
            string idempotencyKey,
            string name,
            ClientBackendStatus status,
            bool hasUid,
            Action<ClientCommandOutcome> completed)
        {
            if (completed == null)
                return;
            var request = ClientSetupRequests.CommandRequest(callable, idempotencyKey, name);
            if (!ClientSetupRequests.TryValidateCommandRequest(callable, request))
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

        static ClientSetupReadOutcome ParseRead(object raw)
        {
            if (!ClientEnvelope.TryParse(raw, out var envelope, out var fault))
                return new ClientSetupReadOutcome(fault, default);
            return new ClientSetupReadOutcome(ClientCallableFault.None, envelope);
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
            if (exception is ClientCommandException command && command.DetailsCode == "UNAUTHENTICATED")
                return ClientCallableFault.MissingAuth;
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
            return Fail(ClientCallableFault.ServerUnavailable, "");
        }

        static ClientCommandOutcome Fail(ClientCallableFault fault, string detailsCode)
        {
            return new ClientCommandOutcome(fault, default, detailsCode, 0);
        }
    }
}
