using System;
using Firebase.Crashlytics;

namespace LogistiCore.Backend
{
    /// <summary>
    /// Firebase Crashlytics (13.17.0; owner, 27 Dec): crashes and unhandled errors of the published game. The app starts with
    /// collection off (AndroidManifest.xml, IosBuildCapabilities); it is turned on here, only for the approved live
    /// project, once <see cref="ClientLaunchSwitches.CrashReports"/> is on. No player id, company, message of our own or
    /// custom key is ever added to a report.
    /// </summary>
    internal static class CrashReports
    {
        /// <summary>Pure: only the live project, only with the owner's switch.</summary>
        internal static bool Wanted(bool approved, ClientConnectionDecision decision)
        {
            return approved && decision == ClientConnectionDecision.ConnectToProduction;
        }

        /// <summary>Called once the Firebase app exists. A report service that fails must not take the game with it.</summary>
        internal static void Apply(ClientConnectionDecision decision)
        {
            try
            {
                Crashlytics.IsCrashlyticsCollectionEnabled = Wanted(ClientLaunchSwitches.CrashReports, decision);
            }
            catch (Exception exception)
            {
                GameLog.Error("Firebase", "Crash reports unavailable (" + exception.GetType().Name + ").");
            }
        }
    }
}
