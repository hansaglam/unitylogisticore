using System;
using UnityEngine;

namespace LogistiCore.Backend
{
    /// <summary>Which asset <see cref="ClientEnvironmentSettings.Load()"/> returned.</summary>
    public enum ClientEnvironmentSource
    {
        BuiltInDefault = 0,
        Shared = 1,
        Local = 2
    }

    /// <summary>
    /// The live (Production) Firebase app values. They stay EMPTY in the committed asset and are filled only in the
    /// gitignored LocalClientEnvironment asset on the machine that makes the release build. Firebase gives iOS and
    /// Android their own app id and API key; the build uses the pair of its platform.
    /// </summary>
    [Serializable]
    public sealed class ClientProductionProfile
    {
        [SerializeField] string projectId = "";
        [SerializeField] string iosAppId = "";
        [SerializeField] string iosApiKey = "";
        [SerializeField] string androidAppId = "";
        [SerializeField] string androidApiKey = "";

        internal string ProjectId => projectId ?? "";
        internal string IosAppId => iosAppId ?? "";
        internal string IosApiKey => iosApiKey ?? "";
        internal string AndroidAppId => androidAppId ?? "";
        internal string AndroidApiKey => androidApiKey ?? "";

        /// <summary>The app id of the platform this player is built for (Android, otherwise iOS).</summary>
        internal string PlatformAppId
        {
            get
            {
#if UNITY_ANDROID
                return AndroidAppId;
#else
                return IosAppId;
#endif
            }
        }

        /// <summary>The API key of the platform this player is built for (Android, otherwise iOS).</summary>
        internal string PlatformApiKey
        {
            get
            {
#if UNITY_ANDROID
                return AndroidApiKey;
#else
                return IosApiKey;
#endif
            }
        }

        /// <summary>
        /// Every value is filled and the project is not a demo (emulator) project. A partial profile is never used.
        /// </summary>
        public bool IsComplete
        {
            get
            {
                return HasText(projectId)
                    && !IsDemoProject(projectId)
                    && HasText(iosAppId)
                    && HasText(iosApiKey)
                    && HasText(androidAppId)
                    && HasText(androidApiKey);
            }
        }

        /// <summary>True when no value is filled (the committed state).</summary>
        public bool IsEmpty
        {
            get
            {
                return !HasText(projectId)
                    && !HasText(iosAppId)
                    && !HasText(iosApiKey)
                    && !HasText(androidAppId)
                    && !HasText(androidApiKey);
            }
        }

        internal void Configure(
            string nextProjectId,
            string nextIosAppId,
            string nextIosApiKey,
            string nextAndroidAppId,
            string nextAndroidApiKey)
        {
            projectId = nextProjectId ?? "";
            iosAppId = nextIosAppId ?? "";
            iosApiKey = nextIosApiKey ?? "";
            androidAppId = nextAndroidAppId ?? "";
            androidApiKey = nextAndroidApiKey ?? "";
        }

        static bool IsDemoProject(string value)
        {
            return value.Trim().StartsWith("demo-", StringComparison.Ordinal);
        }

        static bool HasText(string value)
        {
            return !string.IsNullOrWhiteSpace(value);
        }
    }

    /// <summary>
    /// Client environment selection from ONE place: <see cref="Environment"/> picks Unconfigured, LocalEmulator,
    /// Development or Production. The committed asset stays Unconfigured with every value empty. Emulator values and
    /// the Production profile belong in the gitignored LocalClientEnvironment resource, which wins when present.
    /// Production is still refused unless <see cref="ClientLaunchSwitches.ProductionApproved"/> (committed, off) is on
    /// and the profile is complete; see <see cref="ClientConnectionPolicy"/>.
    /// </summary>
    public sealed class ClientEnvironmentSettings : ScriptableObject
    {
        public const string SharedResourceName = "ClientEnvironment";
        public const string LocalResourceName = "LocalClientEnvironment";

        [SerializeField]
        [Header("Unconfigured is the only safe default. Do not paste production configuration.")]
        ClientBackendEnvironment environment = ClientBackendEnvironment.Unconfigured;

        [SerializeField] string projectId = "";
        [SerializeField] string appId = "";
        [SerializeField] string apiKey = "";
        [SerializeField] string emulatorHost = "";
        [SerializeField] int emulatorFirestorePort;
        [SerializeField] int emulatorAuthPort;
        [SerializeField] string functionsEmulatorOrigin = "";
        [SerializeField] string functionsRegion = "";

        [SerializeField]
        [Tooltip("Optional: the Firebase project's GCM sender id (its project number). Empty: no push notifications. Never commit a real one.")]
        string messagingSenderId = "";

        [SerializeField]
        [Header("Production profile: leave EMPTY here. Fill only in the gitignored LocalClientEnvironment.")]
        ClientProductionProfile production = new ClientProductionProfile();

        public ClientBackendEnvironment Environment => environment;

        internal string ProjectId => projectId ?? "";
        internal string AppId => appId ?? "";
        internal string ApiKey => apiKey ?? "";
        internal string EmulatorHost => emulatorHost ?? "";
        internal int EmulatorFirestorePort => emulatorFirestorePort;
        internal int EmulatorAuthPort => emulatorAuthPort;
        internal string FunctionsEmulatorOrigin => functionsEmulatorOrigin ?? "";
        internal string FunctionsRegion => functionsRegion ?? "";

        /// <summary>
        /// The sender id the SDK app is created with (iOS GCMSenderID, the project number), in every environment; empty
        /// by default. Without it Firebase Messaging is never started: the iOS SDK throws a native exception that
        /// ends the app when FCM is configured with no sender id.
        /// </summary>
        internal string ConnectionMessagingSenderId => (messagingSenderId ?? "").Trim();

        public ClientProductionProfile Production => production ?? (production = new ClientProductionProfile());

        /// <summary>Project id the SDK app is created with: the Production profile's in Production, otherwise the emulator/development one.</summary>
        internal string ConnectionProjectId =>
            environment == ClientBackendEnvironment.Production ? Production.ProjectId : ProjectId;

        internal string ConnectionAppId =>
            environment == ClientBackendEnvironment.Production ? Production.PlatformAppId : AppId;

        internal string ConnectionApiKey =>
            environment == ClientBackendEnvironment.Production ? Production.PlatformApiKey : ApiKey;

        public static ClientEnvironmentSettings Load()
        {
            ClientEnvironmentSource source;
            return Load(out source);
        }

        internal static ClientEnvironmentSettings Load(out ClientEnvironmentSource source)
        {
            var local = Resources.Load<ClientEnvironmentSettings>(LocalResourceName);
            var shared = Resources.Load<ClientEnvironmentSettings>(SharedResourceName);
            source = SourceOf(local, shared);
            return Select(local, shared);
        }

        internal static ClientEnvironmentSource SourceOf(
            ClientEnvironmentSettings local,
            ClientEnvironmentSettings shared)
        {
            if (local != null)
                return ClientEnvironmentSource.Local;
            if (shared != null)
                return ClientEnvironmentSource.Shared;
            return ClientEnvironmentSource.BuiltInDefault;
        }

        internal static ClientEnvironmentSettings Select(
            ClientEnvironmentSettings local,
            ClientEnvironmentSettings shared)
        {
            if (local != null)
                return local;
            if (shared != null)
                return shared;
            return CreateInstance<ClientEnvironmentSettings>();
        }

        public void Configure(
            ClientBackendEnvironment backendEnvironment,
            string nextProjectId = "",
            string nextAppId = "",
            string nextApiKey = "",
            string nextEmulatorHost = "",
            int nextEmulatorFirestorePort = 0,
            int nextEmulatorAuthPort = 0,
            string nextFunctionsEmulatorOrigin = "",
            string nextFunctionsRegion = "")
        {
            environment = backendEnvironment;
            projectId = nextProjectId ?? "";
            appId = nextAppId ?? "";
            apiKey = nextApiKey ?? "";
            emulatorHost = nextEmulatorHost ?? "";
            emulatorFirestorePort = nextEmulatorFirestorePort;
            emulatorAuthPort = nextEmulatorAuthPort;
            functionsEmulatorOrigin = nextFunctionsEmulatorOrigin ?? "";
            functionsRegion = nextFunctionsRegion ?? "";
        }

        /// <summary>Test and editor seam: the optional messaging sender id. Never called with a real value in committed code.</summary>
        internal void ConfigureMessaging(string nextMessagingSenderId)
        {
            messagingSenderId = nextMessagingSenderId ?? "";
        }

        /// <summary>Test and editor seam: fills the Production profile. Never called with real values in committed code.</summary>
        internal void ConfigureProduction(
            string nextProjectId,
            string nextIosAppId,
            string nextIosApiKey,
            string nextAndroidAppId,
            string nextAndroidApiKey)
        {
            Production.Configure(nextProjectId, nextIosAppId, nextIosApiKey, nextAndroidAppId, nextAndroidApiKey);
        }

        public ClientConnectionRequest ToRequest()
        {
            return new ClientConnectionRequest(
                environment,
                HasText(projectId) && HasText(appId) && HasText(apiKey),
                HasEmulatorEndpoint(),
                Production.IsComplete);
        }

        internal bool HasEmulatorEndpoint()
        {
            var hostReady = HasText(emulatorHost);
            if (hostReady && IsPort(emulatorFirestorePort))
                return true;
            if (hostReady && IsPort(emulatorAuthPort))
                return true;
            return HasText(functionsEmulatorOrigin) && HasText(functionsRegion);
        }

        static bool HasText(string value)
        {
            return !string.IsNullOrWhiteSpace(value);
        }

        static bool IsPort(int port)
        {
            return port >= 1 && port <= 65535;
        }
    }
}
