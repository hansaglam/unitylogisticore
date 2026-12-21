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
    }
}
