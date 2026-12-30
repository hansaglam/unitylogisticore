using LogistiCore.Backend;
using LogistiCore.Map;
using LogistiCore.UI;

namespace LogistiCore.Opening
{
    /// <summary>
    /// When the opening lets the player into the game (owner, 30 Dec: the game and its connection load behind the opening).
    /// The map must be up, and either the player's company has been read or the game has something to say itself: the
    /// welcome, the company name, or "we cannot reach the server" (<see cref="ConnectionCard"/>).
    /// </summary>
    static class OpeningGate
    {
        /// <summary>The map is up and nothing came for this long: the game opens as it is.</summary>
        public const float LongestWait = 12f;

        /// <summary>The answer must hold this long: between the connection and the sign-in's first news there is a gap.</summary>
        public const float Settle = 0.3f;

        /// <summary>Pure: whether the game behind the opening can be shown.</summary>
        internal static bool Open(ClientBackendPhase phase, CompanySetupStep step, bool needsPlayer, bool outOfReach, bool screenOpen)
        {
            if (screenOpen || outOfReach)
                return true;
            if (phase == ClientBackendPhase.Idle || phase == ClientBackendPhase.Starting)
                return false;
            return !AppMoments.SetupPending(step, needsPlayer);
        }

        public static bool Open()
        {
            return Open(FirebaseClient.Current.Phase, MapCompanySetup.Step, MapCompanySetup.NeedsPlayer, MapCompanySetup.OutOfReach, FirstRunOpen);
        }

        /// <summary>One of the first run's screens is up behind the film: it is there for the player.</summary>
        static bool FirstRunOpen => ConnectionCard.AnyOpen || AccountSignInPanel.AnyOpen || CompanyNamePanel.AnyOpen
            || MapHeadquartersPanel.AnyOpen || FounderWelcomeCard.AnyOpen;
    }
}
