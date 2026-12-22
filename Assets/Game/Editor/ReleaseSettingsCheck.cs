using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LogistiCore.Backend;

namespace LogistiCore.EditorTools
{
    internal enum ReleaseCheckStatus
    {
        Ok,
        Missing,
        Decide
    }

    internal readonly struct ReleaseCheckLine
    {
        public ReleaseCheckLine(string name, ReleaseCheckStatus status, string detail)
        {
            Name = name;
            Status = status;
            Detail = detail;
        }

        public string Name { get; }
        public ReleaseCheckStatus Status { get; }
        public string Detail { get; }
    }

    /// <summary>
    /// The player settings the release check reads. It never holds a keystore or key password: the menu does not
    /// read them and nothing here prints them.
    /// </summary>
    internal sealed class ReleaseSettingsSnapshot
    {
        public string BundleVersion = "";
        public int AndroidVersionCode;
        public string IosBuildNumber = "";
        public string AndroidApplicationId = "";
        public string IosApplicationId = "";
        public bool UseCustomKeystore;
        public string KeystoreName = "";
        public string KeyaliasName = "";
        public string AppleTeamId = "";
        public bool ShowSplashScreen;
        public bool ShowUnityLogo;
        public int SplashLogoCount;
        public string IosTargetDevice = "";
        public ClientBackendEnvironment Environment;
        public bool HasLocalEnvironment;
        public bool IosApplicationIconSet;
        public bool IosMarketingIconSet;
        public bool AndroidIconKindsAvailable;
        public bool AndroidLegacyIconSet;
        public bool AndroidAdaptiveIconSet;
    }

    /// <summary>
    /// Release settings rules from docs/release/build-ve-yayin.md, as pure logic: the live app is 1.0.32 (33), the
    /// application id never changes, v2.0 is 2.0.0 with Android versionCode 200 and iOS build 1 on iPhone only.
    /// Reports only; the menu that feeds it changes nothing.
    /// </summary>
    internal static class ReleaseSettingsCheck
    {
        public const string ApplicationId = "com.ethemsincar.logisticore";
        public const string LiveVersionName = "1.0.32";
        public const int LiveVersionCode = 33;
        public const string IphoneOnly = "iPhoneOnly";

        public static IReadOnlyList<ReleaseCheckLine> Evaluate(ReleaseSettingsSnapshot s)
        {
            return new[]
            {
                Version(s.BundleVersion),
                AndroidVersionCode(s.AndroidVersionCode),
                IosBuild(s.IosBuildNumber),
                Id("Android application id", s.AndroidApplicationId),
                Id("iOS bundle id", s.IosApplicationId),
                Keystore(s),
                TeamId(s.AppleTeamId),
                Splash(s),
                TargetDevice(s.IosTargetDevice),
                Environment(s.Environment, s.HasLocalEnvironment),
                IosIcon(s),
                AndroidIcon(s)
            };
        }

        public static string Format(IReadOnlyList<ReleaseCheckLine> lines)
        {
            var missing = 0;
            var decide = 0;
            var text = new StringBuilder();
            foreach (var line in lines)
            {
                if (line.Status == ReleaseCheckStatus.Missing)
                {
                    missing++;
                }
                else if (line.Status == ReleaseCheckStatus.Decide)
                {
                    decide++;
                }

                text.Append('\n').Append(Label(line.Status)).Append("  ").Append(line.Name).Append(": ").Append(line.Detail);
            }

            return $"[LogistiCore] Release settings: {lines.Count - missing - decide} OK, {missing} MISSING, {decide} DECIDE"
                + text;
        }

        public static string Label(ReleaseCheckStatus status)
        {
            switch (status)
            {
                case ReleaseCheckStatus.Ok:
                    return "OK     ";
                case ReleaseCheckStatus.Missing:
                    return "MISSING";
                default:
                    return "DECIDE ";
            }
        }

        internal static bool TryParseVersion(string value, out int[] parts)
        {
            parts = null;
            var pieces = (value ?? "").Split('.');
            if (pieces.Length != 3)
            {
                return false;
            }

            var result = new int[3];
            for (var i = 0; i < 3; i++)
            {
                var piece = pieces[i];
                if (piece.Length == 0 || piece.Length > 9 || (piece.Length > 1 && piece[0] == '0'))
                {
                    return false;
                }

                foreach (var c in piece)
                {
                    if (c < '0' || c > '9')
                    {
                        return false;
                    }
                }

                result[i] = int.Parse(piece, CultureInfo.InvariantCulture);
            }

            parts = result;
            return true;
        }

        internal static int CompareVersions(int[] a, int[] b)
        {
            for (var i = 0; i < 3; i++)
            {
                if (a[i] != b[i])
                {
                    return a[i] < b[i] ? -1 : 1;
                }
            }

            return 0;
        }

        static ReleaseCheckLine Version(string value)
        {
            const string Title = "Version";
            if (!TryParseVersion(value, out var parts))
            {
                return new ReleaseCheckLine(Title, ReleaseCheckStatus.Missing,
                    $"'{value}' is not MAJOR.MINOR.PATCH (v2.0 is 2.0.0)");
            }

            TryParseVersion(LiveVersionName, out var live);
            return CompareVersions(parts, live) > 0
                ? new ReleaseCheckLine(Title, ReleaseCheckStatus.Ok, $"{value} (live {LiveVersionName})")
                : new ReleaseCheckLine(Title, ReleaseCheckStatus.Missing,
                    $"{value} is not above the live {LiveVersionName}");
        }

        static ReleaseCheckLine AndroidVersionCode(int code)
        {
            const string Title = "Android versionCode";
            return code > LiveVersionCode
                ? new ReleaseCheckLine(Title, ReleaseCheckStatus.Ok, $"{code} (live {LiveVersionCode})")
                : new ReleaseCheckLine(Title, ReleaseCheckStatus.Missing,
                    $"{code} must be above the live {LiveVersionCode} (v2.0 starts at 200)");
        }

        /// <summary>
        /// App Store Connect build numbers restart with each version, so the owner's rule (21 Dec) is build 1 for
        /// 2.0.0, independent of the Android versionCode. An uploaded or rejected build needs the next number.
        /// </summary>
        static ReleaseCheckLine IosBuild(string value)
        {
            const string Title = "iOS build number";
            var text = value ?? "";
            if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var build) || build <= 0)
            {
                return new ReleaseCheckLine(Title, ReleaseCheckStatus.Missing,
                    $"'{text}' is not set (positive integer, 1 for a new version)");
            }

            return new ReleaseCheckLine(Title, ReleaseCheckStatus.Ok,
                $"{build} (restarts per version; +1 after each upload)");
        }

        static ReleaseCheckLine Id(string title, string value)
        {
            return value == ApplicationId
                ? new ReleaseCheckLine(title, ReleaseCheckStatus.Ok, value)
                : new ReleaseCheckLine(title, ReleaseCheckStatus.Missing,
                    $"'{value}' differs from the live {ApplicationId}; do not ship another id");
        }

        static ReleaseCheckLine Keystore(ReleaseSettingsSnapshot s)
        {
            const string Title = "Android keystore";
            var file = Path.GetFileName(s.KeystoreName ?? "");
            if (!s.UseCustomKeystore || file.Length == 0 || string.IsNullOrEmpty(s.KeyaliasName))
            {
                return new ReleaseCheckLine(Title, ReleaseCheckStatus.Missing,
                    "custom keystore with the existing upload key is not configured");
            }

            return new ReleaseCheckLine(Title, ReleaseCheckStatus.Ok, $"{file}, alias {s.KeyaliasName}");
        }

        static ReleaseCheckLine TeamId(string value)
        {
            const string Title = "Apple team id";
            return string.IsNullOrWhiteSpace(value)
                ? new ReleaseCheckLine(Title, ReleaseCheckStatus.Missing, "empty; signing is chosen in Xcode by hand")
                : new ReleaseCheckLine(Title, ReleaseCheckStatus.Ok, "set");
        }

        static ReleaseCheckLine Splash(ReleaseSettingsSnapshot s)
        {
            const string Title = "Splash logo";
            if (!s.ShowSplashScreen)
            {
                return new ReleaseCheckLine(Title, ReleaseCheckStatus.Ok, "splash screen off");
            }

            if (s.ShowUnityLogo)
            {
                return new ReleaseCheckLine(Title, ReleaseCheckStatus.Missing,
                    "Made with Unity logo is on (Personal can turn it off)");
            }

            return s.SplashLogoCount > 0
                ? new ReleaseCheckLine(Title, ReleaseCheckStatus.Ok, $"own logo ({s.SplashLogoCount}), Unity logo off")
                : new ReleaseCheckLine(Title, ReleaseCheckStatus.Missing, "Unity logo off but no own logo in the list");
        }

        static ReleaseCheckLine TargetDevice(string value)
        {
            const string Title = "iOS target device";
            return value == IphoneOnly
                ? new ReleaseCheckLine(Title, ReleaseCheckStatus.Ok, "iPhone only, as the live app")
                : new ReleaseCheckLine(Title, ReleaseCheckStatus.Decide,
                    $"{value}; the live app is iPhone only and iPad support can never be dropped once shipped");
        }

        static ReleaseCheckLine Environment(ClientBackendEnvironment environment, bool hasLocal)
        {
            const string Title = "Client environment";
            var source = hasLocal ? "LocalClientEnvironment (gitignored)" : "ClientEnvironment";
            return environment == ClientBackendEnvironment.Production
                ? new ReleaseCheckLine(Title, ReleaseCheckStatus.Ok, $"Production from {source}")
                : new ReleaseCheckLine(Title, ReleaseCheckStatus.Missing,
                    $"{environment} from {source}; the live setting is made with the owner at launch (LIVE_HOLD)");
        }

        static ReleaseCheckLine IosIcon(ReleaseSettingsSnapshot s)
        {
            const string Title = "iOS app icon";
            if (s.IosApplicationIconSet && s.IosMarketingIconSet)
            {
                return new ReleaseCheckLine(Title, ReleaseCheckStatus.Ok, "application and App Store (1024) icons set");
            }

            return new ReleaseCheckLine(Title, ReleaseCheckStatus.Missing,
                s.IosMarketingIconSet ? "application icons empty" : "App Store (1024) icon empty");
        }

        static ReleaseCheckLine AndroidIcon(ReleaseSettingsSnapshot s)
        {
            const string Title = "Android app icon";
            if (!s.AndroidIconKindsAvailable)
            {
                return new ReleaseCheckLine(Title, ReleaseCheckStatus.Missing,
                    "Android icon slots unavailable (is Android Build Support installed?)");
            }

            if (s.AndroidLegacyIconSet && s.AndroidAdaptiveIconSet)
            {
                return new ReleaseCheckLine(Title, ReleaseCheckStatus.Ok, "adaptive and legacy icons set");
            }

            if (s.AndroidLegacyIconSet)
            {
                return new ReleaseCheckLine(Title, ReleaseCheckStatus.Ok, "legacy icons set, adaptive empty");
            }

            return new ReleaseCheckLine(Title, ReleaseCheckStatus.Missing, "legacy icon empty");
        }
    }
}
