namespace LogistiCore.Map
{
    public enum MapModule
    {
        None = 0,
        Fleet = 1,
        Jobs = 2,
        Warehouses = 3,

        /// <summary>
        /// Retired: the old commodity market screen was removed (9 December). The value and its hidden
        /// rail slot stay so rail indices do not shift; nothing opens for it. The Company tab's
        /// "Marketplace" button is a locked coming-soon action (player-to-player vehicle trading, March).
        /// </summary>
        Market = 4,
        Road = 5
    }

    public static class MapModuleIds
    {
        public const int FirstRail = 0;
        public const int LastRail = 4;
        public const int FirstTransport = 5;
        public const int LastTransport = 7;

        /// <summary>
        /// Fleet, Jobs and Warehouses moved from the map rail into the bottom tabs (Fleet, Contracts,
        /// Facility); the market slot is retired. Their rail rows stay built but hidden, so rail
        /// indices, <c>ShowModule</c>, and <c>OpenManagement</c> keep working for the tabs.
        /// </summary>
        public const int FirstTabbed = 0;
        public const int LastTabbed = 3;

        /// <summary>
        /// The first rail row still shown on the map (Road).
        /// </summary>
        public const int FirstVisibleRail = 4;

        /// <summary>
        /// Rows still shown on the rail: Road and the three coming-soon transport modes.
        /// </summary>
        public const int VisibleRailCount = LastTransport - FirstVisibleRail + 1;

        /// <summary>True for a module whose screen was removed; opening it does nothing.</summary>
        public static bool IsRetired(MapModule module)
        {
            return module == MapModule.Market;
        }

        public static bool IsTabbed(int railIndex)
        {
            return railIndex >= FirstTabbed && railIndex <= LastTabbed;
        }

        public static bool IsTransport(int railIndex)
        {
            return railIndex >= FirstTransport && railIndex <= LastTransport;
        }

        public static bool TryFromRail(int railIndex, out MapModule module)
        {
            if (railIndex < FirstRail || railIndex > LastRail)
            {
                module = MapModule.None;
                return false;
            }

            module = (MapModule)(railIndex + 1);
            return true;
        }

        public static int RailIndex(MapModule module)
        {
            if (module == MapModule.None)
                return -1;

            return (int)module - 1;
        }
    }
}
