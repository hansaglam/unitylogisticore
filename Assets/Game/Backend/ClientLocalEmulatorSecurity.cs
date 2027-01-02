using System;

namespace LogistiCore.Backend
{
    /// <summary>
    /// Fail-closed local emulator read gate. Does not approve Development or Production (Production reads go
    /// through <see cref="ClientReadAuthorization"/> and <see cref="ClientLiveLaunchGate"/>).
    /// Does not flip ClientConnectionAuthorization.
    /// </summary>
    public static class ClientLocalEmulatorSecurity
    {
        public const int AuthPort = 9099;
        public const int FirestorePort = 8080;
        public const int FunctionsPort = 5001;
        public const string FunctionsOrigin = "http://127.0.0.1:5001";
        public const string InvalidProjectDetail = "Local emulator project id is not demo-logisticore-local.";
        public const string NonLoopbackDetail = "Local emulator host is not loopback.";
        public const string MissingEndpointDetail = "Local emulator Auth, Firestore, or Functions endpoint is missing.";
        public const string InvalidEndpointDetail = "Local emulator endpoints are not the approved loopback ports.";

        public static bool TryValidate(ClientEnvironmentSettings settings, out string fault)
        {
            fault = MissingEndpointDetail;
            if (settings == null)
                return false;
            if (settings.Environment != ClientBackendEnvironment.LocalEmulator)
            {
                fault = ClientConnectionPolicy.MissingEmulatorDetail;
                return false;
            }

            if (!string.Equals(settings.ProjectId, ClientProtocol.DemoProjectId, StringComparison.Ordinal))
            {
                fault = InvalidProjectDetail;
                return false;
            }

            if (string.IsNullOrWhiteSpace(settings.AppId) || string.IsNullOrWhiteSpace(settings.ApiKey))
            {
                fault = ClientConnectionPolicy.MissingEmulatorDetail;
                return false;
            }

            if (!ClientEmulatorAuthPolicy.IsLoopbackEmulatorHost(settings.EmulatorHost))
            {
                fault = NonLoopbackDetail;
                return false;
            }

            if (settings.EmulatorAuthPort != AuthPort
                || settings.EmulatorFirestorePort != FirestorePort)
            {
                fault = InvalidEndpointDetail;
                return false;
            }

            if (!TryValidateFunctionsOrigin(settings.FunctionsEmulatorOrigin)
                || !string.Equals(settings.FunctionsRegion, ClientProtocol.FunctionsRegion, StringComparison.Ordinal))
            {
                fault = InvalidEndpointDetail;
                return false;
            }

            fault = null;
            return true;
        }

        public static bool AllowsLiveReads(ClientEnvironmentSettings settings, ClientBackendStatus status)
        {
            if (status.Environment == ClientBackendEnvironment.Production
                || status.Decision == ClientConnectionDecision.Refused
                || status.Decision == ClientConnectionDecision.StayOffline)
                return false;
            if (status.Decision != ClientConnectionDecision.ConnectToEmulator)
                return false;
            if (status.Phase != ClientBackendPhase.Ready)
                return false;
            return TryValidate(settings, out _);
        }

        public static bool TryValidateFunctionsOrigin(string origin)
        {
            if (string.IsNullOrWhiteSpace(origin))
                return false;
            Uri uri;
            if (!Uri.TryCreate(origin.Trim(), UriKind.Absolute, out uri))
                return false;
            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
                return false;
            if (!ClientEmulatorAuthPolicy.IsLoopbackEmulatorHost(uri.Host))
                return false;
            if (uri.Port != FunctionsPort)
                return false;
            if (!string.IsNullOrEmpty(uri.UserInfo))
                return false;
            if (!string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
                return false;
            var path = uri.AbsolutePath;
            return path == "/" || string.IsNullOrEmpty(path);
        }
    }

    /// <summary>
    /// Live read gate. In Production reads open through <see cref="ClientLiveLaunchGate"/>, the same predicate as live
    /// commands (both committed launch switches, a complete Production profile, a ready ConnectToProduction connection).
    /// LocalEmulator keeps the unchanged emulator read gate
    /// (<see cref="ClientLocalEmulatorSecurity.AllowsLiveReads"/>). Everything else is closed.
    /// </summary>
    public static class ClientReadAuthorization
    {
        public static bool IsApproved(ClientBackendStatus status)
        {
            if (ClientConnectionAuthorization.Approved)
                return true;
            return AllowsLiveReads(ClientJobsRuntime.Settings, status);
        }

        public static bool AllowsLiveReads(ClientEnvironmentSettings settings, ClientBackendStatus status)
        {
            return AllowsLiveReads(
                settings,
                status,
                ClientLaunchSwitches.ProductionApproved,
                ClientLaunchSwitches.LiveCommands);
        }

        /// <summary>Test seam: the read decision with the two committed launch switches given explicitly.</summary>
        internal static bool AllowsLiveReads(
            ClientEnvironmentSettings settings,
            ClientBackendStatus status,
            bool productionApproved,
            bool liveCommands)
        {
            if (settings == null)
                return false;
            return AllowsLiveReads(
                settings.Environment,
                settings.Production.IsComplete,
                ClientLocalEmulatorSecurity.AllowsLiveReads(settings, status),
                status,
                productionApproved,
                liveCommands);
        }

        /// <summary>
        /// Test seam: the read decision from the settings facts. <paramref name="emulatorReadsAllowed"/> is the unchanged
        /// <see cref="ClientLocalEmulatorSecurity.AllowsLiveReads"/> answer; Production goes through the shared launch gate.
        /// </summary>
        internal static bool AllowsLiveReads(
            ClientBackendEnvironment settingsEnvironment,
            bool productionProfileComplete,
            bool emulatorReadsAllowed,
            ClientBackendStatus status,
            bool productionApproved,
            bool liveCommands)
        {
            if (ClientLiveLaunchGate.Opens(settingsEnvironment, productionProfileComplete, status, productionApproved, liveCommands))
                return true;
            return emulatorReadsAllowed;
        }
    }

    /// <summary>
    /// The one Production predicate shared by live reads and live commands, so they can never diverge: settings and
    /// status both Production, a complete Production profile, a ready ConnectToProduction connection, and both committed
    /// switches (<see cref="ClientLaunchSwitches.ProductionApproved"/>, <see cref="ClientLaunchSwitches.LiveCommands"/>)
    /// on. The owner opened both on 30 Dec 2026; the profile is never committed, so a plain checkout still connects to nothing.
    /// </summary>
    public static class ClientLiveLaunchGate
    {
        public static bool Opens(ClientEnvironmentSettings settings, ClientBackendStatus status)
        {
            return Opens(settings, status, ClientLaunchSwitches.ProductionApproved, ClientLaunchSwitches.LiveCommands);
        }

        /// <summary>Test seam: the shared decision with the two committed launch switches given explicitly.</summary>
        internal static bool Opens(
            ClientEnvironmentSettings settings,
            ClientBackendStatus status,
            bool productionApproved,
            bool liveCommands)
        {
            if (settings == null)
                return false;
            return Opens(settings.Environment, settings.Production.IsComplete, status, productionApproved, liveCommands);
        }

        /// <summary>Test seam: the shared decision from the settings facts and the two switches.</summary>
        internal static bool Opens(
            ClientBackendEnvironment settingsEnvironment,
            bool productionProfileComplete,
            ClientBackendStatus status,
            bool productionApproved,
            bool liveCommands)
        {
            if (!productionApproved)
                return false;
            return ClientCommandAuthorization.AllowsLiveFunctions(
                settingsEnvironment,
                productionProfileComplete,
                status,
                liveCommands);
        }
    }

    /// <summary>
    /// Command gates. Outside Production they reuse the local emulator read bar (unchanged). Live Functions
    /// dispatch (LIVE_HOLD) opens only through <see cref="ClientLiveLaunchGate"/> (shared with live reads): Production, a
    /// complete Production profile, a ready ConnectToProduction connection and both committed switches
    /// (<see cref="ClientLaunchSwitches.ProductionApproved"/>, <see cref="ClientLaunchSwitches.LiveCommands"/>) on.
    /// Anything less fails with LIVE_HOLD.
    /// </summary>
    public static class ClientCommandAuthorization
    {
        public const string LiveHoldDetail = "Live gameplay commands are not authorized.";

        public static bool IsApproved(ClientBackendStatus status)
        {
            if (status.Environment == ClientBackendEnvironment.Production)
                return AllowsLiveFunctions(ClientJobsRuntime.Settings, status);
            return ClientLocalEmulatorSecurity.AllowsLiveReads(ClientJobsRuntime.Settings, status);
        }

        /// <summary>Live commands open through <see cref="ClientLiveLaunchGate"/>, the same predicate as live reads.</summary>
        public static bool AllowsLiveFunctions(ClientEnvironmentSettings settings, ClientBackendStatus status)
        {
            return ClientLiveLaunchGate.Opens(settings, status);
        }

        /// <summary>Test seam: the command decision from the settings facts and the two committed launch switches.</summary>
        internal static bool AllowsLiveFunctions(
            ClientBackendEnvironment settingsEnvironment,
            bool productionProfileComplete,
            ClientBackendStatus status,
            bool productionApproved,
            bool liveCommands)
        {
            return ClientLiveLaunchGate.Opens(
                settingsEnvironment,
                productionProfileComplete,
                status,
                productionApproved,
                liveCommands);
        }

        /// <summary>
        /// The Production core of <see cref="ClientLiveLaunchGate"/> (which adds ProductionApproved), with the settings facts
        /// and the LiveCommands switch given explicitly; also the test seam.
        /// </summary>
        internal static bool AllowsLiveFunctions(
            ClientBackendEnvironment settingsEnvironment,
            bool productionProfileComplete,
            ClientBackendStatus status,
            bool liveCommands)
        {
            if (!liveCommands)
                return false;
            if (settingsEnvironment != ClientBackendEnvironment.Production
                || status.Environment != ClientBackendEnvironment.Production)
                return false;
            if (!productionProfileComplete)
                return false;
            return status.Decision == ClientConnectionDecision.ConnectToProduction
                && status.Phase == ClientBackendPhase.Ready;
        }

        /// <summary>
        /// The one dispatch check every command invoker runs before CallAsync; false means LIVE_HOLD.
        /// Needs <see cref="AllowsLiveFunctions(ClientEnvironmentSettings, ClientBackendStatus)"/> and a ready SDK app;
        /// outside Production the existing local emulator gate still applies on top.
        /// </summary>
        public static bool AllowsDispatch(ClientEnvironmentSettings settings, ClientBackendStatus status, bool sdkAppReady)
        {
            if (!AllowsLiveFunctions(settings, status) || !sdkAppReady)
                return false;
            if (status.Environment == ClientBackendEnvironment.Production)
                return true;
            return ClientLocalEmulatorSecurity.AllowsLiveReads(settings, status);
        }

        /// <summary>
        /// Owner, 22 Dec, decision 2 (a), extended in the second round: the first-setup commands only (create the company,
        /// make its economy ready, provision the starter fleet and facility, choose the headquarters). They go out only
        /// on the local emulator. Every other command, and these in every other environment, stay behind
        /// <see cref="AllowsDispatch(ClientEnvironmentSettings, ClientBackendStatus, bool)"/> (LIVE_HOLD).
        /// </summary>
        public static readonly string[] EmulatorFirstRunCallables =
        {
            ClientCallableCatalog.CreateCompany,
            ClientCallableCatalog.InitializeCompanyEconomy,
            ClientCallableCatalog.ProvisionCompanyStarterFleet,
            ClientFacilityCallables.ProvisionCompanyStarterFacility,
            ClientCityCallables.SelectHeadquarters
        };

        /// <summary>
        /// Owner, 23 Dec: the commands behind the game's own buttons also go out on the local emulator, so purchases, hiring,
        /// deliveries, construction and rewards can be tried against the real server code. Named one by one: a new command
        /// stays held until it is added here. deleteMyAccount is left out on purpose.
        /// </summary>
        public static readonly string[] EmulatorPlayCallables =
        {
            ClientCallableCatalog.AcceptContract,
            ClientCallableCatalog.StartDelivery,
            ClientCallableCatalog.RerouteDelivery,
            ClientCallableCatalog.ResolveRoadMoment,
            ClientCallableCatalog.ClaimDeliveryReward,
            ClientCallableCatalog.RefreshMyAcquisitionOffers,
            ClientCallableCatalog.BuyTruckWithDriver,
            ClientCallableCatalog.HireDriver,
            ClientCityCallables.UnlockCity,
            ClientFacilityCallables.PlaceStructure,
            ClientFacilityCallables.CancelConstruction,
            ClientFacilityCallables.ClaimStructureCompletion,
            ClientFacilityMomentCallables.ResolveFacilityMoment,
            ClientStaffCallables.HireStaff,
            ClientStaffCallables.FireStaff,
            ClientStaffCallables.ClaimOfflineEarnings,
            ClientDailyCallables.ClaimLoginReward,
            ClientDailyCallables.ClaimQuestReward,
            // 25 Dec: only the pretend store has evidence the emulator accepts (STORE_PURCHASE_CONTRACT §6); no real payment.
            ClientStoreCallables.ClaimStorePurchase,
            // 29 Dec: only the pretend ad network signs what the emulator accepts (AD_REWARD_CONTRACT §9).
            ClientAdCallables.BeginAdReward,
            ClientAdCallables.ClaimAdReward,
            // 2 Jan 2027: the company's name, once free and then for LGC (COMPANY_CONTRACT).
            ClientSetupCallables.RenameCompany,
            // 2 Jan 2027: the second truck, a gift (FLEET_CONTRACT).
            ClientSetupCallables.ClaimTeamGift
        };

        /// <summary>
        /// The dispatch check for <paramref name="callable"/>: <see cref="AllowsDispatch(ClientEnvironmentSettings, ClientBackendStatus, bool)"/>,
        /// or, for <see cref="EmulatorFirstRunCallables"/> and <see cref="EmulatorPlayCallables"/> only, a connection to the local emulator. The emulator check
        /// comes from the environment, not from a build flag: validated LocalEmulator settings (demo project, loopback
        /// host, approved ports), a ready ConnectToEmulator connection and never Production
        /// (<see cref="ClientLocalEmulatorSecurity.AllowsLiveReads"/>).
        /// </summary>
        public static bool AllowsDispatch(string callable, ClientEnvironmentSettings settings, ClientBackendStatus status, bool sdkAppReady)
        {
            if (AllowsDispatch(settings, status, sdkAppReady))
                return true;
            return AllowsEmulator(callable, ClientLocalEmulatorSecurity.AllowsLiveReads(settings, status), sdkAppReady);
        }

        /// <summary>Pure: a listed command on a validated emulator connection with a ready Firebase app.</summary>
        internal static bool AllowsEmulator(string callable, bool emulatorConnection, bool sdkAppReady)
        {
            return sdkAppReady && emulatorConnection && IsEmulatorCallable(callable);
        }

        public static bool IsEmulatorCallable(string callable)
        {
            return IsEmulatorFirstRunCallable(callable) || Array.IndexOf(EmulatorPlayCallables, callable) >= 0;
        }

        public static bool IsEmulatorFirstRunCallable(string callable)
        {
            return Array.IndexOf(EmulatorFirstRunCallables, callable) >= 0;
        }
    }
}
