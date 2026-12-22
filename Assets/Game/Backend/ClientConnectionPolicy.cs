namespace LogistiCore.Backend
{
    public enum ClientBackendEnvironment
    {
        Unconfigured = 0,
        LocalEmulator = 1,
        Development = 2,
        Production = 3
    }

    public enum ClientConnectionDecision
    {
        StayOffline = 0,
        Refused = 1,
        ConnectToEmulator = 2,
        ConnectToDevelopment = 3,
        ConnectToProduction = 4
    }

    public enum ClientBackendPhase
    {
        Idle = 0,
        Offline = 1,
        Refused = 2,
        Starting = 3,
        Ready = 4,
        Failed = 5
    }

    /// <summary>
    /// Facts the connection policy is allowed to see. Project ids and keys stay on the settings asset.
    /// </summary>
    public readonly struct ClientConnectionRequest
    {
        public ClientConnectionRequest(
            ClientBackendEnvironment environment,
            bool hasAppConfiguration,
            bool hasEmulatorEndpoint)
            : this(environment, hasAppConfiguration, hasEmulatorEndpoint, false)
        {
        }

        public ClientConnectionRequest(
            ClientBackendEnvironment environment,
            bool hasAppConfiguration,
            bool hasEmulatorEndpoint,
            bool hasProductionProfile)
        {
            Environment = environment;
            HasAppConfiguration = hasAppConfiguration;
            HasEmulatorEndpoint = hasEmulatorEndpoint;
            HasProductionProfile = hasProductionProfile;
        }

        public static ClientConnectionRequest Unconfigured =>
            new ClientConnectionRequest(ClientBackendEnvironment.Unconfigured, false, false);

        public ClientBackendEnvironment Environment { get; }
        public bool HasAppConfiguration { get; }
        public bool HasEmulatorEndpoint { get; }

        /// <summary>The Production profile is complete (every value filled, not a demo project).</summary>
        public bool HasProductionProfile { get; }
    }

    /// <summary>
    /// Decides whether this process may open a Firebase connection.
    /// Production is refused while <see cref="ClientLaunchSwitches.ProductionApproved"/> is off (it is off in the
    /// repo) or the Production profile is incomplete. Missing development or emulator configuration never selects
    /// another environment.
    /// </summary>
    public static class ClientConnectionPolicy
    {
        public const string OfflineDetail = "Unconfigured. No Firebase connection was opened.";
        public const string MissingDevelopmentDetail = "Development configuration is missing. Production was not used.";
        public const string MissingEmulatorDetail = "Emulator configuration is missing. Production was not used.";
        public const string ProductionDetail = "Production is disabled. No Firebase connection was opened.";
        public const string ProductionNotApprovedReason = "ClientLaunchSwitches.ProductionApproved is off.";
        public const string ProductionProfileReason = "The Production profile is empty or incomplete.";
        public const string UnrecognizedDetail = "The backend environment is not recognized. No Firebase connection was opened.";

        public static ClientConnectionDecision Decide(ClientConnectionRequest request)
        {
            return Decide(request, ClientLaunchSwitches.ProductionApproved);
        }

        /// <summary>Test seam: the same decision with the committed switch given explicitly.</summary>
        internal static ClientConnectionDecision Decide(ClientConnectionRequest request, bool productionApproved)
        {
            switch (request.Environment)
            {
                case ClientBackendEnvironment.Unconfigured:
                    return ClientConnectionDecision.StayOffline;
                case ClientBackendEnvironment.Development:
                    return request.HasAppConfiguration
                        ? ClientConnectionDecision.ConnectToDevelopment
                        : ClientConnectionDecision.Refused;
                case ClientBackendEnvironment.LocalEmulator:
                    return request.HasAppConfiguration && request.HasEmulatorEndpoint
                        ? ClientConnectionDecision.ConnectToEmulator
                        : ClientConnectionDecision.Refused;
                case ClientBackendEnvironment.Production:
                    return productionApproved && request.HasProductionProfile
                        ? ClientConnectionDecision.ConnectToProduction
                        : ClientConnectionDecision.Refused;
                default:
                    return ClientConnectionDecision.Refused;
            }
        }

        /// <summary>
        /// Why Production is refused for <paramref name="request"/>; empty when it is not Production or not refused.
        /// Names only switches and missing facts, never configuration values.
        /// </summary>
        internal static string[] ProductionRefusalReasons(ClientConnectionRequest request, bool productionApproved)
        {
            if (request.Environment != ClientBackendEnvironment.Production)
                return new string[0];
            if (!productionApproved && !request.HasProductionProfile)
                return new[] { ProductionNotApprovedReason, ProductionProfileReason };
            if (!productionApproved)
                return new[] { ProductionNotApprovedReason };
            if (!request.HasProductionProfile)
                return new[] { ProductionProfileReason };
            return new string[0];
        }

        public static string Describe(ClientBackendEnvironment environment, ClientConnectionDecision decision)
        {
            if (decision == ClientConnectionDecision.StayOffline)
                return OfflineDetail;

            if (decision != ClientConnectionDecision.Refused)
                return UnrecognizedDetail;

            switch (environment)
            {
                case ClientBackendEnvironment.Development:
                    return MissingDevelopmentDetail;
                case ClientBackendEnvironment.LocalEmulator:
                    return MissingEmulatorDetail;
                case ClientBackendEnvironment.Production:
                    return ProductionDetail;
                default:
                    return UnrecognizedDetail;
            }
        }
    }
}
