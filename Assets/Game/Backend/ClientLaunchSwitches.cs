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
        /// Live gameplay commands may be sent and live reads made in Production (with ProductionApproved and a complete
        /// profile; one shared predicate, ClientLiveLaunchGate). Off: every live command fails with LIVE_HOLD, in every
        /// environment, and every Production read is refused.
        /// </summary>
        public const bool LiveCommands = false;
    }
}
