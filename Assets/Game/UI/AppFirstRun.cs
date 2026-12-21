namespace LogistiCore.UI
{
    /// <summary>What the first run shows next on the world map.</summary>
    public enum FirstRunStep
    {
        /// <summary>Nothing: not on the map, something is already open, or every step is done.</summary>
        None = 0,

        /// <summary>The sign-in screen: Apple, Google or continue as a guest (v2.0 plan G1).</summary>
        Welcome = 1,

        /// <summary>The headquarters screen (Ş9): the backend has a city state and no headquarters.</summary>
        Headquarters = 2,

        /// <summary>The city read is still on its way: the guide waits for it, at most <see cref="AppFirstRun.HoldSeconds"/>.</summary>
        Wait = 3,

        /// <summary>The first-run guide (<see cref="AppTutorial"/>).</summary>
        Guide = 4
    }

    /// <summary>
    /// The first run's order (owner, 21 Dec): sign in or continue as a guest, then choose the headquarters, then the
    /// guide. Pure, so every combination is tested; <see cref="AppMoments"/> asks it once a frame on the world map and
    /// opens what it answers. The headquarters screen is due whenever the trusted city state has no headquarters, so
    /// a player from before v2.0 sees it once too, and it keeps coming back until the backend has one. A city read
    /// still on its way holds the guide (so the guide does not open under the headquarters screen) for at most
    /// <see cref="HoldSeconds"/>; a read that fails, or a game with no backend, never holds it.
    /// </summary>
    public static class AppFirstRun
    {
        /// <summary>The longest the guide waits for the city read on the first run.</summary>
        public const float HoldSeconds = 8f;

        public static FirstRunStep Next(
            bool onMap,
            bool overlayOpen,
            bool welcomeDue,
            bool headquartersDue,
            bool headquartersLoading,
            bool guideDue,
            float heldSeconds)
        {
            if (!onMap || overlayOpen)
                return FirstRunStep.None;
            if (welcomeDue)
                return FirstRunStep.Welcome;
            if (headquartersDue)
                return FirstRunStep.Headquarters;
            if (!guideDue)
                return FirstRunStep.None;
            if (headquartersLoading && heldSeconds < HoldSeconds)
                return FirstRunStep.Wait;
            return FirstRunStep.Guide;
        }
    }
}
