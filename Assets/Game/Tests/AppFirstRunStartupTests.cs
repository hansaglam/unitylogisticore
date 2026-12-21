using LogistiCore.Backend;
using LogistiCore.UI;
using NUnit.Framework;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Device bug (22 Dec, iOS simulator, fresh install): the first-run guide opened while Firebase was still starting,
    /// so the welcome could not be decided yet; the welcome then came over the guide. While the welcome is not yet
    /// decidable nothing else opens, at most <see cref="AppFirstRun.WelcomeHoldSeconds"/>. Engine-free.
    /// </summary>
    public sealed class AppFirstRunStartupTests
    {
        static AppFirstRunFacts FreshInstall(float welcomeHeld)
        {
            // The first map frames on a fresh install: no user, no city read, the guide unseen, Firebase starting.
            return new AppFirstRunFacts
            {
                OnMap = true,
                WelcomePending = true,
                WelcomeHeldSeconds = welcomeHeld,
                GuideDue = true
            };
        }

        [Test]
        public void StartupRace_TheGuideWaitsWhileTheWelcomeIsNotYetKnown()
        {
            Assert.AreEqual(FirstRunStep.WaitWelcome, AppFirstRun.Next(FreshInstall(0f)), "the reported bug: this was Guide");
            Assert.AreEqual(FirstRunStep.WaitWelcome, AppFirstRun.Next(FreshInstall(AppFirstRun.WelcomeHoldSeconds - 0.1f)));

            var ready = FreshInstall(3f);
            ready.WelcomePending = false;
            ready.WelcomeDue = true;
            Assert.AreEqual(FirstRunStep.Welcome, AppFirstRun.Next(ready), "Firebase ready: the welcome first");

            ready.OverlayOpen = true;
            Assert.AreEqual(FirstRunStep.None, AppFirstRun.Next(ready), "the welcome is open: the guide waits behind it");
        }

        [Test]
        public void StartupRace_HasABound()
        {
            Assert.AreEqual(FirstRunStep.Guide, AppFirstRun.Next(FreshInstall(AppFirstRun.WelcomeHoldSeconds)),
                "Firebase never started: the guide still comes");
            Assert.Greater(AppFirstRun.WelcomeHoldSeconds, AppFirstRun.HoldSeconds);
        }

        [Test]
        public void StartupRace_HoldsTheHeadquartersToo_AndAnOpenOverlayWins()
        {
            var facts = FreshInstall(0f);
            facts.HeadquartersDue = true;
            Assert.AreEqual(FirstRunStep.WaitWelcome, AppFirstRun.Next(facts), "sign-in comes before the headquarters");
            facts.OverlayOpen = true;
            Assert.AreEqual(FirstRunStep.None, AppFirstRun.Next(facts), "an open guide: no welcome or anything over it");
            facts = FreshInstall(0f);
            facts.OverlayOpen = true;
            facts.WelcomeDue = true;
            Assert.AreEqual(FirstRunStep.None, AppFirstRun.Next(facts), "the welcome never opens over an open guide");
        }

        [Test]
        public void WelcomePending_OnlyWhileFirebaseMayStillStart()
        {
            Assert.IsTrue(AppFirstRun.WelcomePending(true, false, true, false, ClientBackendPhase.Starting));
            Assert.IsTrue(AppFirstRun.WelcomePending(true, false, true, false, ClientBackendPhase.Idle), "not started yet");
            Assert.IsFalse(AppFirstRun.WelcomePending(true, false, true, true, ClientBackendPhase.Starting), "the SDK app is ready: WelcomeDue decides");
            Assert.IsFalse(AppFirstRun.WelcomePending(true, false, true, false, ClientBackendPhase.Ready));
            Assert.IsFalse(AppFirstRun.WelcomePending(true, false, true, false, ClientBackendPhase.Offline), "the demo: no welcome is coming");
            Assert.IsFalse(AppFirstRun.WelcomePending(true, false, true, false, ClientBackendPhase.Refused));
            Assert.IsFalse(AppFirstRun.WelcomePending(true, false, true, false, ClientBackendPhase.Failed));
            Assert.IsFalse(AppFirstRun.WelcomePending(false, false, true, false, ClientBackendPhase.Starting), "sign-in off");
            Assert.IsFalse(AppFirstRun.WelcomePending(true, true, true, false, ClientBackendPhase.Starting), "seen");
            Assert.IsFalse(AppFirstRun.WelcomePending(true, false, false, false, ClientBackendPhase.Starting), "no provider on this device");
        }

        [Test]
        public void OldOverload_KeepsItsAnswers()
        {
            Assert.AreEqual(FirstRunStep.Guide, AppFirstRun.Next(true, false, false, false, false, true, 0f));
            Assert.AreEqual(FirstRunStep.Wait, AppFirstRun.Next(true, false, false, false, true, true, 0f));
            Assert.AreEqual(FirstRunStep.Welcome, AppFirstRun.Next(true, false, true, true, false, true, 0f));
        }
    }
}
