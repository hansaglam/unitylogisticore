using LogistiCore.Backend;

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
        Guide = 4,

        /// <summary>
        /// The welcome cannot be decided yet (Firebase is still starting, so it is not known whether a sign-in can
        /// finish): nothing else opens, at most <see cref="AppFirstRun.WelcomeHoldSeconds"/>.
        /// </summary>
        WaitWelcome = 5,

        /// <summary>The company name screen (owner, 22 Dec, second round): setup needs the player (a name, or "Try again").</summary>
        Company = 6,

        /// <summary>
        /// First setup is under way without the player (an existing company's state is being read or completed):
        /// the headquarters and the guide wait, at most <see cref="AppFirstRun.SetupHoldSeconds"/>.
        /// </summary>
        WaitSetup = 7,

        /// <summary>
        /// The welcome closed on a sign-in (guest, Apple or Google) whose session has not reached first setup yet:
        /// nothing else opens, at most <see cref="AppFirstRun.SignInHoldSeconds"/>.
        /// </summary>
        WaitSignIn = 8,

        /// <summary>"Welcome back, Founder!" once, for a player of the first game (<see cref="FounderWelcomeCard"/>).</summary>
        Founder = 9,

        /// <summary>
        /// The player is signed in and the backend does not answer first setup's reads: one card says so
        /// (<see cref="ConnectionCard"/>), and neither the headquarters nor the guide opens over a game that has no data.
        /// </summary>
        Connection = 10
    }

    /// <summary>What the welcome does with a sign-in's result (<see cref="AppFirstRun.AfterWelcomeSignIn"/>).</summary>
    public enum WelcomeAfterSignIn
    {
        /// <summary>Signed in: the welcome is seen and closes; the first run waits for the session.</summary>
        Close = 0,

        /// <summary>No Firebase app in this build (the demo): the welcome is seen and closes, no session is coming.</summary>
        CloseWithoutSession = 1,

        /// <summary>The sign-in failed: the welcome stays, unseen, with the "try again" line.</summary>
        StayWithError = 2,

        /// <summary>The player cancelled the provider's sheet: the welcome stays, unseen, with no line.</summary>
        StayQuiet = 3
    }

    /// <summary>What the first run knows this frame (<see cref="AppFirstRun.Next(AppFirstRunFacts)"/>).</summary>
    public struct AppFirstRunFacts
    {
        public bool OnMap;
        public bool OverlayOpen;
        public bool WelcomeDue;

        /// <summary>The welcome may still become due: sign-in is on, it is unseen, a provider is on this device and Firebase is starting.</summary>
        public bool WelcomePending;

        /// <summary>Seconds the first run has waited for the welcome to become decidable.</summary>
        public float WelcomeHeldSeconds;

        /// <summary>First setup needs the player: the name screen (<see cref="LogistiCore.Map.MapCompanySetup.NeedsPlayer"/>).</summary>
        public bool CompanyDue;

        /// <summary>First setup is under way and not done; the headquarters needs its economy first.</summary>
        public bool SetupPending;

        /// <summary>First setup's last read did not get through (<see cref="LogistiCore.Map.MapCompanySetup.OutOfReach"/>).</summary>
        public bool OutOfReach;

        /// <summary>Seconds the first run has waited for first setup's current step.</summary>
        public float SetupHeldSeconds;

        /// <summary>
        /// The welcome closed on a sign-in, and its session has not reached first setup yet (Firebase's auth state
        /// has not named the user, so the company is not known).
        /// </summary>
        public bool SignInPending;

        /// <summary>Seconds the first run has waited for the sign-in's session.</summary>
        public float SignInHeldSeconds;

        /// <summary>The backend named a founder and this device has not shown the welcome (<see cref="FounderWelcome.Due"/>).</summary>
        public bool FounderDue;

        /// <summary>The company is being read again after its economy was made: it says whether the player is a founder.</summary>
        public bool FounderPending;

        /// <summary>A signed-in player's first setup is done: the cities it asked for decide what comes next.</summary>
        public bool SetupDone;

        public bool HeadquartersDue;
        public bool HeadquartersLoading;
        public bool GuideDue;

        /// <summary>Seconds the guide has waited for the city read.</summary>
        public float HeldSeconds;
    }

    /// <summary>
    /// The first run's order (owner, 21 Dec; the company name added 22 Dec): sign in or continue as a guest, then name
    /// the company (only without one), then a founder's welcome (once), then choose the headquarters, then the guide. Pure, so every combination is tested; <see cref="AppMoments"/> asks it once a frame on the world map and
    /// opens what it answers. The headquarters screen is due whenever the trusted city state has no headquarters, so
    /// a player from before v2.0 sees it once too, and it keeps coming back until the backend has one. A city read
    /// still on its way holds the guide (so the guide does not open under the headquarters screen) for at most
    /// <see cref="HoldSeconds"/>; a read that fails, or a game with no backend, never holds it.
    /// </summary>
    public static class AppFirstRun
    {
        /// <summary>The longest the guide waits for the city read on the first run.</summary>
        public const float HoldSeconds = 8f;

        /// <summary>
        /// The longest the first run waits for Firebase to start before it decides that no welcome is coming (a
        /// device that never gets there still sees the guide).
        /// </summary>
        public const float WelcomeHoldSeconds = 20f;

        /// <summary>
        /// The longest one step of first setup runs without the player before the connection card says that it is still
        /// trying. An answer starts it over: a slow server that does answer is not "out of reach".
        /// </summary>
        public const float SetupHoldSeconds = 20f;

        /// <summary>The longest the first run waits for a welcome sign-in's session to reach first setup.</summary>
        public const float SignInHoldSeconds = 20f;

        public static FirstRunStep Next(AppFirstRunFacts facts)
        {
            if (!facts.OnMap || facts.OverlayOpen)
                return FirstRunStep.None;
            if (facts.WelcomeDue)
                return FirstRunStep.Welcome;
            // Device bug (22 Dec): the guide opened while Firebase was starting, when the welcome was not yet known.
            if (facts.WelcomePending && facts.WelcomeHeldSeconds < WelcomeHoldSeconds)
                return FirstRunStep.WaitWelcome;
            // Owner's run of 36ee2fe: the welcome closed on "Continue as guest" before its session reached first
            // setup, and the guide opened in that gap. Nothing opens until the setup knows the player (then the name,
            // the headquarters or the guide follow), at most the bound.
            if (facts.SignInPending && facts.SignInHeldSeconds < SignInHoldSeconds)
                return FirstRunStep.WaitSignIn;
            // Owner, 22 Dec: sign-in, then the company name, then the headquarters (selectHeadquarters needs the
            // company's economy, so never before setup is done), then the guide.
            if (facts.CompanyDue)
                return FirstRunStep.Company;
            // Played against a server that went away (27 Dec): after the hold the guide opened over an empty game. A signed-in
            // player whose company is not known gets the connection card instead, at once when a read failed.
            if (facts.SetupPending)
                return facts.OutOfReach || facts.SetupHeldSeconds >= SetupHoldSeconds ? FirstRunStep.Connection : FirstRunStep.WaitSetup;
            if (facts.FounderPending && facts.SetupHeldSeconds < SetupHoldSeconds)
                return FirstRunStep.WaitSetup;
            if (facts.FounderDue)
                return FirstRunStep.Founder;
            if (facts.HeadquartersDue)
                return FirstRunStep.Headquarters;
            // Owner's first live run (31 Dec): with the guide seen already nothing waited here, and the map stood empty
            // until the city read brought the headquarters screen.
            if ((facts.GuideDue || facts.SetupDone) && facts.HeadquartersLoading && facts.HeldSeconds < HoldSeconds)
                return FirstRunStep.Wait;
            return facts.GuideDue ? FirstRunStep.Guide : FirstRunStep.None;
        }

        /// <summary>
        /// Pure: the steps in which the player waits for the server with nothing to do, so <see cref="SetupWaitCard"/> says
        /// what is going on. (Firebase's own start before the welcome is on the device, and behind the opening film.)
        /// </summary>
        public static bool ShowsWait(FirstRunStep step)
        {
            return step == FirstRunStep.WaitSignIn || step == FirstRunStep.WaitSetup || step == FirstRunStep.Wait;
        }

        /// <summary>The order without the welcome's startup hold (kept for its callers and tests).</summary>
        public static FirstRunStep Next(
            bool onMap,
            bool overlayOpen,
            bool welcomeDue,
            bool headquartersDue,
            bool headquartersLoading,
            bool guideDue,
            float heldSeconds)
        {
            return Next(new AppFirstRunFacts
            {
                OnMap = onMap,
                OverlayOpen = overlayOpen,
                WelcomeDue = welcomeDue,
                HeadquartersDue = headquartersDue,
                HeadquartersLoading = headquartersLoading,
                GuideDue = guideDue,
                HeldSeconds = heldSeconds
            });
        }

        /// <summary>
        /// Pure (iOS run, 22 Dec: a tap during the first run selected Hatay and its city panel stayed behind the name,
        /// headquarters and guide cards): while the first run waits or opens a card, a map tap selects no city. The
        /// headquarters screen's own choosing takes map taps (<paramref name="headquartersChoosing"/>); its done card
        /// does not.
        /// </summary>
        public static bool HoldsMapTaps(FirstRunStep step, bool headquartersChoosing, bool headquartersOpen)
        {
            if (headquartersChoosing)
                return false;
            if (headquartersOpen)
                return true;
            return step != FirstRunStep.None && step != FirstRunStep.Headquarters;
        }

        /// <summary>A step that opens a first-run card: a selected city and its panel are cleared first.</summary>
        public static bool OpensCard(FirstRunStep step)
        {
            return step == FirstRunStep.Welcome || step == FirstRunStep.Company || step == FirstRunStep.Founder
                || step == FirstRunStep.Headquarters || step == FirstRunStep.Guide || step == FirstRunStep.Connection;
        }

        /// <summary>
        /// Pure: what the welcome does after "Continue as guest" (<paramref name="guest"/>) or an Apple or Google
        /// sign-in answers. (A provider's account collision is the player's own choice, handled before this.)
        /// </summary>
        internal static WelcomeAfterSignIn AfterWelcomeSignIn(bool guest, AccountSignInOutcome outcome)
        {
            // Owner's run of 36ee2fe: a guest sign-in that failed closed the welcome as seen and the guide came. Only
            // the demo build without Firebase (Unavailable) plays on without a session; any other failure stays.
            if (guest && outcome == AccountSignInOutcome.Unavailable)
                return WelcomeAfterSignIn.CloseWithoutSession;
            if (guest)
                return outcome == AccountSignInOutcome.SignedIn || outcome == AccountSignInOutcome.Linked
                    ? WelcomeAfterSignIn.Close
                    : WelcomeAfterSignIn.StayWithError;
            if (outcome == AccountSignInOutcome.SignedIn || outcome == AccountSignInOutcome.Linked)
                return WelcomeAfterSignIn.Close;
            return outcome == AccountSignInOutcome.Cancelled ? WelcomeAfterSignIn.StayQuiet : WelcomeAfterSignIn.StayWithError;
        }

        /// <summary>
        /// Pure: the welcome may still become due. Sign-in is on, the welcome is unseen, a provider's token source is
        /// on this device, and Firebase has not finished starting (Idle or Starting), so whether a sign-in can finish
        /// is not known yet. Offline, refused or failed: no welcome is coming.
        /// </summary>
        public static bool WelcomePending(bool signInOn, bool seen, bool providerOnDevice, bool sdkReady, ClientBackendPhase phase)
        {
            return signInOn && !seen && providerOnDevice && !sdkReady
                && (phase == ClientBackendPhase.Idle || phase == ClientBackendPhase.Starting);
        }
    }
}
