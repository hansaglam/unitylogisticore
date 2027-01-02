using System;
using System.Diagnostics;
using LogistiCore.Backend;
using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>What first setup does next (<see cref="MapCompanySetupPlan.Next"/>).</summary>
    public enum CompanySetupStep
    {
        /// <summary>No signed-in session that may read the backend: nothing to do (the demo, or before sign-in).</summary>
        Idle = 0,

        /// <summary>Who the player is and how far they are, in one read; the read steps below are for what it could not say yet.</summary>
        ReadStart = 1,
        ReadCompany = 2,

        /// <summary>No company yet: the name screen asks the player (owner, 22 Dec).</summary>
        NeedName = 3,
        CreateCompany = 4,
        InitializeEconomy = 5,
        ReadFleet = 6,
        ProvisionFleet = 7,
        ReadFacility = 8,
        ProvisionFacility = 9,

        /// <summary>The company, its economy, the starter fleet and the facility exist: the headquarters comes next.</summary>
        Done = 10
    }

    /// <summary>What is known about the signed-in player's setup, from the backend's reads and command results.</summary>
    public struct MapCompanySetupFacts
    {
        public bool Signed;
        public bool IdentityDone;
        public bool CompanyKnown;
        public bool HasCompany;
        public bool EconomyReady;
        public bool FleetKnown;
        public bool FleetReady;
        public bool FacilityKnown;
        public bool FacilityReady;

        /// <summary>The player has given a name for createCompany (the name screen's Continue).</summary>
        public bool NameGiven;
    }

    /// <summary>
    /// The first-setup order (owner, 22 Dec, second round; IDENTITY_CONTRACT, COMPANY_CONTRACT, ECONOMY_CONTRACT,
    /// FLEET_CONTRACT, FACILITY_CONTRACT, CITY_UNLOCK_CONTRACT §6a). Pure, so every combination is tested:
    /// getMyStart (identity, company, fleet and facility at once) → the name screen only when there is no company → createCompany →
    /// initializeCompanyEconomy (createCompany never does it) → the starter fleet and the starter facility (both need
    /// the economy; their order does not matter) → done. The headquarters (selectHeadquarters, which also needs the
    /// economy) and the guide follow in <see cref="LogistiCore.UI.AppFirstRun"/>. Nothing here decides a rule: every
    /// fact comes from the backend.
    /// </summary>
    public static class MapCompanySetupPlan
    {
        public static CompanySetupStep Next(MapCompanySetupFacts facts)
        {
            if (!facts.Signed)
                return CompanySetupStep.Idle;
            if (!facts.IdentityDone)
                return CompanySetupStep.ReadStart;
            if (!facts.CompanyKnown)
                return CompanySetupStep.ReadCompany;
            if (!facts.HasCompany)
                return facts.NameGiven ? CompanySetupStep.CreateCompany : CompanySetupStep.NeedName;
            if (!facts.EconomyReady)
                return CompanySetupStep.InitializeEconomy;
            if (!facts.FleetKnown)
                return CompanySetupStep.ReadFleet;
            if (!facts.FleetReady)
                return CompanySetupStep.ProvisionFleet;
            if (!facts.FacilityKnown)
                return CompanySetupStep.ReadFacility;
            if (!facts.FacilityReady)
                return CompanySetupStep.ProvisionFacility;
            return CompanySetupStep.Done;
        }

        public static bool IsRead(CompanySetupStep step)
        {
            return step == CompanySetupStep.ReadStart
                || step == CompanySetupStep.ReadCompany
                || step == CompanySetupStep.ReadFleet
                || step == CompanySetupStep.ReadFacility;
        }

        public static bool IsCommand(CompanySetupStep step)
        {
            return step == CompanySetupStep.CreateCompany
                || step == CompanySetupStep.InitializeEconomy
                || step == CompanySetupStep.ProvisionFleet
                || step == CompanySetupStep.ProvisionFacility;
        }

        /// <summary>The callable a read or command step sends; empty for the others.</summary>
        public static string Callable(CompanySetupStep step)
        {
            switch (step)
            {
                case CompanySetupStep.ReadStart: return ClientSetupCallables.GetMyStart;
                case CompanySetupStep.ReadCompany: return ClientSetupCallables.GetMyCompanyState;
                case CompanySetupStep.ReadFleet: return ClientSetupCallables.GetMyFleetState;
                case CompanySetupStep.ReadFacility: return ClientSetupCallables.GetMyFacilityState;
                case CompanySetupStep.CreateCompany: return ClientSetupCallables.CreateCompany;
                case CompanySetupStep.InitializeEconomy: return ClientSetupCallables.InitializeCompanyEconomy;
                case CompanySetupStep.ProvisionFleet: return ClientSetupCallables.ProvisionCompanyStarterFleet;
                case CompanySetupStep.ProvisionFacility: return ClientSetupCallables.ProvisionCompanyStarterFacility;
                default: return "";
            }
        }

        /// <summary>The createCompany rejections the name screen explains (COMPANY_CONTRACT, 22 Dec).</summary>
        public static bool IsNameRejection(string detailsCode)
        {
            return detailsCode == "COMPANY_NAME_TOO_SHORT"
                || detailsCode == "COMPANY_NAME_TOO_LONG"
                || detailsCode == "COMPANY_NAME_INVALID_CHARACTERS"
                || detailsCode == "COMPANY_NAME_BLOCKED";
        }
    }

    /// <summary>
    /// Runs first setup for the signed-in player (owner, 22 Dec, second round): <see cref="MapCompanySetupPlan"/> picks
    /// the step, one call at a time. Reads that fail are read again after <see cref="RetrySeconds"/> (never a tight
    /// loop). A command is never re-sent by the client: a failure stops setup until the player taps "Try again", which
    /// reads the state again and re-sends a still-needed command with the same idempotency key (a replay answers with
    /// the first result). A rejected name goes back to the name screen with the backend's reason; the next name gets a
    /// new key. When setup is done the city, economy and fleet reads are asked again, so the headquarters screen
    /// follows. Without a session nothing happens (the demo).
    /// </summary>
    public static class MapCompanySetup
    {
        /// <summary>Least time between two attempts of a read that failed.</summary>
        public const double RetrySeconds = 10d;

        /// <summary>The backend, behind two delegates so tests run without Firebase.</summary>
        internal static Action<string, Action<ClientSetupReadOutcome>> Read = DefaultRead;
        internal static Action<string, string, string, Action<ClientCommandOutcome>> Command = DefaultCommand;

        /// <summary>
        /// The reads setup changed, asked again once when it is done (<see cref="DefaultRefresh"/>); tests replace it.
        /// </summary>
        internal static Action Refresh = DefaultRefresh;

        /// <summary>The backend answers again after it was out of reach; tests replace it.</summary>
        internal static Action Recovered = MapReadRecovery.Now;

        /// <summary>Seconds on a monotonic clock; tests replace it.</summary>
        internal static Func<double> Clock = DefaultClock;

        static readonly Stopwatch Watch = Stopwatch.StartNew();
        static readonly string[] Keys = new string[10];
        static ClientCompanySetupSession _session;
        static ClientBackendStatus _status;
        static MapCompanySetupFacts _facts;
        static string _uid = "";
        static string _name = "";
        static string _companyName = "";
        static string _errorCode = "";
        static bool _inFlight;
        static bool _failed;
        static bool _finished;

        /// <summary>initializeEconomy answered in this session: the company read before it could not name a founder.</summary>
        static bool _economyMade;
        static int _generation;
        static int _version;
        static double _readRetryAt = double.NegativeInfinity;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            ResetForTests();
        }

        public static CompanySetupStep Step => MapCompanySetupPlan.Next(_facts);

        /// <summary>A setup call is on its way.</summary>
        public static bool InFlight => _inFlight;

        /// <summary>A command failed; setup waits for the player's "Try again".</summary>
        public static bool Failed => _failed;

        /// <summary>The backend's code for the last failure or name rejection ("" for none or a transport failure).</summary>
        public static string ErrorCode => _errorCode;

        /// <summary>The company's name from the backend (the read or createCompany's result); "" before one exists.</summary>
        public static string CompanyName => _companyName;

        /// <summary>The server changed the company's name: the facility's sign shows the new one.</summary>
        internal static void TakeName(string name)
        {
            if (!string.IsNullOrEmpty(name) && _companyName.Length > 0)
                _companyName = name;
        }

        /// <summary>Changes whenever something the name screen shows changes.</summary>
        public static int Version => _version;

        /// <summary>Setup needs the player: the name screen (a name, or "Try again" after a failure).</summary>
        public static bool NeedsPlayer => Step == CompanySetupStep.NeedName || (_failed && Step != CompanySetupStep.Idle && Step != CompanySetupStep.Done);

        /// <summary>
        /// A setup call is on its way without the player: the headquarters screen and the guide wait for it. A read
        /// waiting for its retry does not hold them (an unreachable backend falls back to the guide's own short hold).
        /// </summary>
        public static bool Running => _inFlight && !NeedsPlayer;

        /// <summary>
        /// The last setup read did not get through and none has since: the backend is out of reach (or there is no
        /// internet). It stays true while the next try is on its way.
        /// </summary>
        public static bool OutOfReach { get; private set; }

        /// <summary>The company is being read again to learn whether the player is a founder (<see cref="ReadFounder"/>).</summary>
        public static bool FounderPending { get; private set; }

        /// <summary>The refresh after setup went out (once per signed-in session).</summary>
        internal static bool Finished => _finished;

        public static bool Done => Step == CompanySetupStep.Done;

        internal static MapCompanySetupFacts Facts => _facts;

        public static void ResetForTests()
        {
            _generation++;
            _session = null;
            _status = default;
            _facts = default;
            _uid = "";
            _name = "";
            _companyName = "";
            _errorCode = "";
            _inFlight = false;
            _failed = false;
            _finished = false;
            _economyMade = false;
            FounderPending = false;
            FounderWelcome.Clear();
            TeamGift.Clear();
            LogistiCore.Facility.FacilityGrowth.Clear();
            _readRetryAt = double.NegativeInfinity;
            OutOfReach = false;
            Array.Clear(Keys, 0, Keys.Length);
            Read = DefaultRead;
            Command = DefaultCommand;
            Refresh = DefaultRefresh;
            Recovered = MapReadRecovery.Now;
            Clock = DefaultClock;
            _version++;
        }

        public static void BeginPlaySession()
        {
            SignOut();
        }

        /// <summary>The signed-in user (ClientJobsRuntime.NotifyAuth): a new UID starts setup from the beginning.</summary>
        public static void HandleAuth(string uid, ClientBackendStatus status)
        {
            uid = uid ?? "";
            _status = status;
            if (uid.Length == 0)
            {
                SignOut();
                return;
            }

            if (_uid != uid)
            {
                SignOut();
                _uid = uid;
                _facts.Signed = true;
                _version++;
            }

            Advance();
        }

        public static void SignOut()
        {
            _generation++;
            _uid = "";
            _facts = default;
            _name = "";
            _companyName = "";
            _errorCode = "";
            _inFlight = false;
            _failed = false;
            _finished = false;
            _economyMade = false;
            FounderPending = false;
            FounderWelcome.Clear();
            TeamGift.Clear();
            LogistiCore.Facility.FacilityGrowth.Clear();
            _readRetryAt = double.NegativeInfinity;
            OutOfReach = false;
            Array.Clear(Keys, 0, Keys.Length);
            _version++;
        }

        /// <summary>
        /// The name screen's Continue: the trimmed name goes to createCompany. A new name is a new intent with a new
        /// key. Ignored unless setup is waiting for a name.
        /// </summary>
        public static bool SubmitName(string raw)
        {
            if (Step != CompanySetupStep.NeedName || _inFlight)
                return false;
            var name = ClientSetupRequests.TrimName(raw);
            if (name != _name)
                Keys[(int)CompanySetupStep.CreateCompany] = null;
            _name = name;
            _facts.NameGiven = true;
            _errorCode = "";
            _failed = false;
            _version++;
            Advance();
            return true;
        }

        /// <summary>
        /// The player's "Try again" after a failed command: the state is read again (it may have changed, or the
        /// command may have gone through) and a still-needed command goes out with its same key.
        /// </summary>
        public static bool Retry()
        {
            if (!_failed || _inFlight)
                return false;
            _failed = false;
            _errorCode = "";
            _facts.CompanyKnown = false;
            _facts.FleetKnown = false;
            _facts.FacilityKnown = false;
            _readRetryAt = double.NegativeInfinity;
            _version++;
            Advance();
            return true;
        }

        /// <summary>The player's "Try again" on the connection card: the waiting read goes now. True when it went.</summary>
        public static bool RetryRead()
        {
            if (_inFlight || _failed || !MapCompanySetupPlan.IsRead(Step))
                return false;
            _readRetryAt = double.NegativeInfinity;
            Advance();
            return _inFlight;
        }

        /// <summary>Pumped by the first run every frame: a failed read goes again after <see cref="RetrySeconds"/>.</summary>
        public static void TryRefresh()
        {
            if (_inFlight || _failed || !MapCompanySetupPlan.IsRead(Step))
                return;
            if (Clock() < _readRetryAt)
                return;
            Advance();
        }

        /// <summary>The idempotency key of a command step: made once, kept until the step succeeds or the intent changes.</summary>
        internal static string KeyFor(CompanySetupStep step)
        {
            var index = (int)step;
            if (Keys[index] == null)
                Keys[index] = ClientValue.NewIdempotencyKey();
            return Keys[index];
        }

        static void Advance()
        {
            if (_inFlight || _failed)
                return;
            var step = Step;
            if (MapCompanySetupPlan.IsRead(step))
            {
                if (Clock() < _readRetryAt)
                    return;
                Send(step, true);
            }
            else if (MapCompanySetupPlan.IsCommand(step))
            {
                Send(step, false);
            }
            else if (step == CompanySetupStep.Done)
            {
                Finish();
            }
        }

        static void Send(CompanySetupStep step, bool read)
        {
            var gen = _generation;
            _inFlight = true;
            _version++;
            var callable = MapCompanySetupPlan.Callable(step);
            var sent = Clock();
            if (read)
            {
                Read(callable, outcome =>
                {
                    if (gen != _generation)
                        return;
                    _inFlight = false;
                    GameLog.Info("Setup", callable + " answered in " + Milliseconds(sent) + " ms (" + outcome.Fault + ")");
                    OnRead(step, outcome);
                });
                return;
            }

            Command(callable, KeyFor(step), step == CompanySetupStep.CreateCompany ? _name : "", outcome =>
            {
                if (gen != _generation)
                    return;
                _inFlight = false;
                GameLog.Info("Setup", callable + " answered in " + Milliseconds(sent) + " ms (" + outcome.Fault + ")");
                OnCommand(step, outcome);
            });
        }

        /// <summary>For the development log: which step a slow first start waits for.</summary>
        static long Milliseconds(double since) => (long)((Clock() - since) * 1000d);

        static void OnRead(CompanySetupStep step, ClientSetupReadOutcome outcome)
        {
            _version++;
            if (outcome.Fault == ClientCallableFault.MissingAuth)
            {
                SignOut();
                return;
            }

            var result = outcome.Envelope.Result;
            var ok = outcome.Ok && Apply(step, result);
            if (!ok)
            {
                _readRetryAt = Clock() + RetrySeconds;
                OutOfReach = true;
                return;
            }

            _readRetryAt = double.NegativeInfinity;
            var back = OutOfReach;
            OutOfReach = false;
            // The other reads of this start failed in the same moment: they go again with the first answer.
            if (back)
                Recovered();
            Advance();
        }

        /// <summary>Takes a read's facts; false when the answer is not what the contract says (read again later).</summary>
        static bool Apply(CompanySetupStep step, object result)
        {
            switch (step)
            {
                case CompanySetupStep.ReadStart:
                    if (!ClientSetupParser.TryStart(result, out var company, out var fleet, out var facility)
                        || !Apply(CompanySetupStep.ReadCompany, company))
                        return false;
                    _facts.IdentityDone = true;
                    // A part that is missing or unreadable stays unknown: the plan reads it by itself.
                    if (fleet != null)
                        Apply(CompanySetupStep.ReadFleet, fleet);
                    if (facility != null)
                        Apply(CompanySetupStep.ReadFacility, facility);
                    return true;
                case CompanySetupStep.ReadCompany:
                    if (!ClientSetupParser.TryCompany(result, out var hasCompany, out var economyReady, out var name))
                        return false;
                    _facts.CompanyKnown = true;
                    _facts.HasCompany = hasCompany;
                    _facts.EconomyReady = economyReady;
                    _companyName = name;
                    FounderWelcome.Take(result);
                    TeamGift.Take(result);
                    LogistiCore.Facility.FacilityGrowth.Take(result);
                    return true;
                case CompanySetupStep.ReadFleet:
                    if (!ClientSetupParser.TryReadyFlag(result, "starterFleetReady", out var fleetReady))
                        return false;
                    _facts.FleetKnown = true;
                    _facts.FleetReady = fleetReady;
                    return true;
                case CompanySetupStep.ReadFacility:
                    if (!ClientSetupParser.TryReadyFlag(result, "facilityReady", out var facilityReady))
                        return false;
                    _facts.FacilityKnown = true;
                    _facts.FacilityReady = facilityReady;
                    return true;
                default:
                    return false;
            }
        }

        static void OnCommand(CompanySetupStep step, ClientCommandOutcome outcome)
        {
            _version++;
            if (outcome.Fault == ClientCallableFault.MissingAuth)
            {
                SignOut();
                return;
            }

            if (!outcome.Ok)
            {
                if (step == CompanySetupStep.CreateCompany && MapCompanySetupPlan.IsNameRejection(outcome.DetailsCode))
                {
                    // Back to the name screen with the reason; the corrected name is a new intent (a new key).
                    _facts.NameGiven = false;
                    _errorCode = outcome.DetailsCode;
                    Keys[(int)step] = null;
                    return;
                }

                _failed = true;
                _errorCode = outcome.DetailsCode;
                return;
            }

            Keys[(int)step] = null;
            switch (step)
            {
                case CompanySetupStep.CreateCompany:
                    _facts.HasCompany = true;
                    _facts.EconomyReady = false;
                    // A company made now has no fleet or facility yet (both need the economy first): no reads needed.
                    _facts.FleetKnown = true;
                    _facts.FleetReady = false;
                    _facts.FacilityKnown = true;
                    _facts.FacilityReady = false;
                    _companyName = CreatedName(outcome.Envelope.Result);
                    break;
                case CompanySetupStep.InitializeEconomy:
                    _facts.EconomyReady = true;
                    _economyMade = true;
                    break;
                case CompanySetupStep.ProvisionFleet:
                    _facts.FleetReady = true;
                    break;
                case CompanySetupStep.ProvisionFacility:
                    _facts.FacilityReady = true;
                    break;
            }

            Advance();
        }

        /// <summary>createCompany's result names the company as the backend stored it (normalized); else the sent name.</summary>
        static string CreatedName(object result)
        {
            if (ClientValue.TryMap(result, out var map) && ClientValue.TryString(ClientValue.Get(map, "name"), out var name) && name.Length > 0)
                return name;
            return _name;
        }

        static void Finish()
        {
            if (_finished)
                return;
            _finished = true;
            _version++;
            // Everything setup changed is read again, settled reads included: the reads from sign-in ran before the
            // company existed (Empty), and TryRefresh only retries an Error (device run of b2eae55: Company "Tırlar –").
            // The headquarters screen needs the city read to see the economy; the top bar the balance; Fleet and the
            // Company counts the starter truck and driver; the map the facility city (MapWarehouseStore).
            Refresh();
        }

        static void DefaultRefresh()
        {
            MapCityStateRead.RequestTrustedRefresh();
            MapCompanyEconomyRead.RequestTrustedRefresh();
            MapFleetStateRead.RequestTrustedRefresh();
            MapFacilityWarehouseRead.RequestTrustedRefresh();
            // Before the company there was nothing an ad could bring, and no staff to know of: without this the map's
            // "Next goal" card stayed away until the Facility was opened (2 Jan).
            AdRewards.Refresh();
            OfflineEarnings.Refresh();
            // The lists refused while there was no company (jobs, deliveries) are asked at once, not at their next slow try.
            MapReadRecovery.Now();
            ReadFounder();
        }

        /// <summary>
        /// The Founder reward is paid with the economy, after setup's own company read, so a company made now is read
        /// once more. One read, never repeated here: when it fails, the next start's first read carries the founder.
        /// </summary>
        internal static void ReadFounder()
        {
            if (!_economyMade)
                return;
            _economyMade = false;
            FounderPending = true;
            var generation = _generation;
            Read(ClientCallableCatalog.GetMyCompanyState, outcome =>
            {
                if (generation != _generation)
                    return;
                FounderPending = false;
                if (!outcome.Ok)
                    return;
                FounderWelcome.Take(outcome.Envelope.Result);
                TeamGift.Take(outcome.Envelope.Result);
                LogistiCore.Facility.FacilityGrowth.Take(outcome.Envelope.Result);
            });
        }

        internal static void MarkEconomyMadeForTests()
        {
            _economyMade = true;
        }

        static double DefaultClock()
        {
            return Watch.Elapsed.TotalSeconds;
        }

        static void DefaultRead(string callable, Action<ClientSetupReadOutcome> done)
        {
            Session().ReadAsync(callable, _status, _uid.Length > 0, done);
        }

        static void DefaultCommand(string callable, string key, string name, Action<ClientCommandOutcome> done)
        {
            Session().CommandAsync(callable, key, name, _status, _uid.Length > 0, done);
        }

        static ClientCompanySetupSession Session()
        {
            if (_session == null)
            {
                _session = new ClientCompanySetupSession();
                _session.SetInvokers(ClientSetupFunctionsInvoker.Read, ClientSetupFunctionsInvoker.Command);
            }

            return _session;
        }
    }
}
