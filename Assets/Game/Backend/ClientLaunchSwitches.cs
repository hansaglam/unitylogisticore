namespace LogistiCore.Backend
{
    /// <summary>
    /// The committed live-launch switches, in one place. The owner opened the first two on 30 Dec 2026 for the internal test
    /// (docs/release/ic-test.md); each of the others stays false until the owner turns it on. A gitignored local asset cannot
    /// turn one on, and without a complete Production profile (never committed) the open ones connect to nothing.
    /// </summary>
    public static class ClientLaunchSwitches
    {
        /// <summary>Production may connect (with a complete Production profile). Off: Production is refused.</summary>
        public const bool ProductionApproved = true;

        /// <summary>
        /// Live gameplay commands may be sent and live reads made in Production (with ProductionApproved and a complete
        /// profile; one shared predicate, ClientLiveLaunchGate). Off: every live command fails with LIVE_HOLD, in every
        /// environment, and every Production read is refused.
        /// </summary>
        public const bool LiveCommands = true;

        /// <summary>
        /// The App Store and Google Play are connected in a phone build (UnityStoreFront). Off: the store is never asked,
        /// getMyStore is not read and the Shop shows no packs or Altın to buy. It opens with the store checks of the live backend;
        /// a launch without sales leaves it off.
        /// </summary>
        public const bool StorePurchases = false;

        /// <summary>
        /// Firebase Crashlytics may send crash reports from the live project (CrashReports). Off: nothing is collected, in
        /// any environment. It opens together with the live launch, once the privacy text that names it is published.
        /// </summary>
        public const bool CrashReports = false;

        /// <summary>
        /// Google AdMob is asked for rewarded ads in a phone build (AdMobFront). Off: the ad library is never started,
        /// getMyAdRewards is not read and no ad button exists. It opens with the live backend's "rewarded-ads" feature, once the
        /// European message is published in AdMob, the store forms name ads and the privacy text names AdMob.
        /// </summary>
        public const bool RewardedAds = false;
    }
}
