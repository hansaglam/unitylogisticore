using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
#if UNITY_IOS
using UnityEditor.iOS.Xcode;
#endif

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// iOS capabilities the game's code needs, written into the generated Xcode project after every iOS build:
    /// Sign in with Apple (G4, our AuthenticationServices bridge), Push Notifications and the remote-notification
    /// background mode (B1, Firebase Cloud Messaging; development push in a Development build, production otherwise).
    /// Nothing else is changed; signing stays in Xcode. An entitlements file the project already names (another
    /// plugin's) is extended rather than replaced. Info.plist also gets the measurement defaults
    /// (<see cref="MeasurementOff"/>): Firebase Analytics collects nothing until the game turns it on
    /// (AnalyticsUpload), and never the vendor id or ad personalisation. Android has the same in AndroidManifest.xml.
    /// </summary>
    public static class IosBuildCapabilities
    {
        /// <summary>The entitlements file, relative to the Xcode project's folder.</summary>
        public const string EntitlementsPath = "Unity-iPhone/LogistiCore.entitlements";

        /// <summary>Info.plist keys written as false.</summary>
        public static readonly string[] MeasurementOff =
        {
            "FIREBASE_ANALYTICS_COLLECTION_ENABLED",
            "GOOGLE_ANALYTICS_IDFV_COLLECTION_ENABLED",
            "GOOGLE_ANALYTICS_DEFAULT_ALLOW_AD_PERSONALIZATION_SIGNALS",
            // Crash reports wait for the game too (CrashReports).
            "FirebaseCrashlyticsCollectionEnabled"
        };

        [PostProcessBuild(100)]
        public static void OnPostprocessBuild(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS)
                return;
#if UNITY_IOS
            var projectPath = PBXProject.GetPBXProjectPath(path);
            var project = new PBXProject();
            project.ReadFromFile(projectPath);
            var main = project.GetUnityMainTargetGuid();
            var existing = project.GetBuildPropertyForAnyConfig(main, "CODE_SIGN_ENTITLEMENTS");
            var entitlements = string.IsNullOrEmpty(existing) ? EntitlementsPath : existing;
            var capabilities = new ProjectCapabilityManager(projectPath, entitlements, null, main);
            capabilities.AddSignInWithApple();
            capabilities.AddPushNotifications(EditorUserBuildSettings.development);
            capabilities.AddBackgroundModes(BackgroundModesOptions.RemoteNotifications);
            capabilities.WriteToFile();

            var plistPath = Path.Combine(path, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            foreach (var key in MeasurementOff)
                plist.root.SetBoolean(key, false);
            plist.WriteToFile(plistPath);
#endif
        }
    }
}
