using System.Text;

namespace LogistiCore.Backend
{
    /// <summary>
    /// Read-only description of the active client environment: which asset is used, the connection decision and
    /// why it would be refused. It names switches and says whether each value is set; it never prints a value
    /// (project id, app id, API key, host), so it is safe to log.
    /// </summary>
    internal static class ClientEnvironmentReport
    {
        internal const string Title = "LogistiCore client environment (read-only)";
        internal const string NoValuesNote = "Values are never printed; only set/empty.";

        internal static string Build(ClientEnvironmentSettings settings, ClientEnvironmentSource source)
        {
            return Build(settings, source, ClientLaunchSwitches.ProductionApproved);
        }

        internal static string Build(
            ClientEnvironmentSettings settings,
            ClientEnvironmentSource source,
            bool productionApproved)
        {
            var text = new StringBuilder();
            text.AppendLine(Title);
            text.AppendLine("Source: " + SourceName(source));

            var request = settings == null ? ClientConnectionRequest.Unconfigured : settings.ToRequest();
            var decision = ClientConnectionPolicy.Decide(request, productionApproved);
            text.AppendLine("Environment: " + request.Environment);
            text.AppendLine("Decision: " + decision);
            text.AppendLine("ProductionApproved switch: " + OnOff(productionApproved));

            text.AppendLine("Why:");
            foreach (var reason in Reasons(settings, request, decision, productionApproved))
                text.AppendLine("- " + reason);

            if (settings != null)
            {
                text.AppendLine("Emulator profile: project " + EmulatorProject(settings.ProjectId)
                    + ", app id " + SetOrEmpty(settings.AppId)
                    + ", api key " + SetOrEmpty(settings.ApiKey)
                    + ", host " + EmulatorHost(settings.EmulatorHost)
                    + ", functions origin " + SetOrEmpty(settings.FunctionsEmulatorOrigin));
                var production = settings.Production;
                text.AppendLine("Production profile: project id " + SetOrEmpty(production.ProjectId)
                    + ", iOS app id " + SetOrEmpty(production.IosAppId)
                    + ", iOS api key " + SetOrEmpty(production.IosApiKey)
                    + ", Android app id " + SetOrEmpty(production.AndroidAppId)
                    + ", Android api key " + SetOrEmpty(production.AndroidApiKey)
                    + ", complete " + YesNo(production.IsComplete));
            }

            text.Append(NoValuesNote);
            return text.ToString();
        }

        static string[] Reasons(
            ClientEnvironmentSettings settings,
            ClientConnectionRequest request,
            ClientConnectionDecision decision,
            bool productionApproved)
        {
            switch (request.Environment)
            {
                case ClientBackendEnvironment.Unconfigured:
                    return new[] { ClientConnectionPolicy.OfflineDetail };
                case ClientBackendEnvironment.Production:
                    if (decision == ClientConnectionDecision.ConnectToProduction)
                        return new[] { "Production would connect: the switch is on and the profile is complete." };
                    return ClientConnectionPolicy.ProductionRefusalReasons(request, productionApproved);
                case ClientBackendEnvironment.LocalEmulator:
                    string fault;
                    if (ClientLocalEmulatorSecurity.TryValidate(settings, out fault))
                        return new[] { "Local emulator values pass (demo-logisticore-local on loopback)." };
                    return new[] { decision == ClientConnectionDecision.Refused
                        ? ClientConnectionPolicy.MissingEmulatorDetail
                        : "Connects, but live reads stay closed: " + fault };
                case ClientBackendEnvironment.Development:
                    return new[] { decision == ClientConnectionDecision.Refused
                        ? ClientConnectionPolicy.MissingDevelopmentDetail
                        : "Development connects; live reads and commands stay closed." };
                default:
                    return new[] { ClientConnectionPolicy.UnrecognizedDetail };
            }
        }

        static string SourceName(ClientEnvironmentSource source)
        {
            switch (source)
            {
                case ClientEnvironmentSource.Local:
                    return "LocalClientEnvironment (gitignored, wins)";
                case ClientEnvironmentSource.Shared:
                    return "ClientEnvironment (committed)";
                default:
                    return "built-in default (no asset found)";
            }
        }

        static string EmulatorProject(string projectId)
        {
            if (string.IsNullOrWhiteSpace(projectId))
                return "empty";
            return projectId == ClientProtocol.DemoProjectId ? "is the demo project" : "set (not the demo project)";
        }

        static string EmulatorHost(string host)
        {
            if (string.IsNullOrWhiteSpace(host))
                return "empty";
            return ClientEmulatorAuthPolicy.IsLoopbackEmulatorHost(host) ? "loopback" : "set (not loopback)";
        }

        static string SetOrEmpty(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? "empty" : "set";
        }

        static string YesNo(bool value)
        {
            return value ? "yes" : "no";
        }

        static string OnOff(bool value)
        {
            return value ? "on" : "off";
        }
    }
}
