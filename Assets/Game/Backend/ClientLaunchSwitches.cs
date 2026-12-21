namespace LogistiCore.Backend
{
    /// <summary>
    /// The committed live-launch switches, in one place. Every switch stays false in the repo until the owner turns them on
    /// at launch (docs/release/build-ve-yayin.md). A gitignored local asset cannot turn them on.
    /// </summary>
    public static class ClientLaunchSwitches
    {
        /// <summary>Production may connect (with a complete Production profile). Off: Production is refused.</summary>
        public const bool ProductionApproved = false;

        /// <summary>
        /// Live gameplay commands may be sent in Production (with ProductionApproved and a complete profile).
        /// Off: every live command fails with LIVE_HOLD, in every environment.
        /// </summary>
        public const bool LiveCommands = false;
    }
}
