using LogistiCore.Backend;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The first run with the company step (owner, 22 Dec, second round): sign-in/guest → company name (only without a
    /// company) → headquarters → guide. Engine-free.
    /// </summary>
    public sealed class AppFirstRunCompanyTests
    {
        static AppFirstRunFacts Map() => new AppFirstRunFacts { OnMap = true, GuideDue = true };

        [Test]
        public void Order_WelcomeThenNameThenHeadquartersThenGuide()
        {
            var facts = Map();
            facts.WelcomeDue = true;
            facts.CompanyDue = true;
            facts.HeadquartersDue = true;
            Assert.AreEqual(FirstRunStep.Welcome, AppFirstRun.Next(facts), "sign-in or guest first");
            facts.WelcomeDue = false;
            Assert.AreEqual(FirstRunStep.Company, AppFirstRun.Next(facts), "then the company name");
            facts.CompanyDue = false;
            Assert.AreEqual(FirstRunStep.Headquarters, AppFirstRun.Next(facts), "then the headquarters");
            facts.HeadquartersDue = false;
            Assert.AreEqual(FirstRunStep.Guide, AppFirstRun.Next(facts), "then the guide");
        }

        [Test]
        public void ExistingCompany_SkipsTheName()
        {
            var facts = Map();
            facts.HeadquartersDue = true;
            Assert.AreEqual(FirstRunStep.Headquarters, AppFirstRun.Next(facts), "a company and no headquarters: only the headquarters");
            facts.HeadquartersDue = false;
            Assert.AreEqual(FirstRunStep.Guide, AppFirstRun.Next(facts));
        }

        [Test]
        public void SetupUnderWay_HoldsTheHeadquartersAndTheGuide_ThenTheConnectionCardSaysSo()
        {
            var facts = Map();
            facts.SetupPending = true;
            facts.HeadquartersDue = true;
            Assert.AreEqual(FirstRunStep.WaitSetup, AppFirstRun.Next(facts));
            facts.SetupHeldSeconds = AppFirstRun.SetupHoldSeconds;
            Assert.AreEqual(FirstRunStep.Connection, AppFirstRun.Next(facts), "past the bound the card says it is still trying; never the guide or the headquarters over a game without data");
            Assert.IsTrue(AppFirstRun.OpensCard(FirstRunStep.Connection));
            facts.SetupHeldSeconds = 0f;
            facts.OutOfReach = true;
            Assert.AreEqual(FirstRunStep.Connection, AppFirstRun.Next(facts), "a read failed: at once");
            facts.OverlayOpen = true;
            Assert.AreEqual(FirstRunStep.None, AppFirstRun.Next(facts), "one card at a time");
            facts.OverlayOpen = false;
            facts.SetupPending = false;
            Assert.AreEqual(FirstRunStep.Headquarters, AppFirstRun.Next(facts));
        }

        [Test]
        public void SetupDone_WaitsForTheCities_AlsoWhenTheGuideWasSeen()
        {
            var facts = new AppFirstRunFacts { OnMap = true, SetupDone = true, HeadquartersLoading = true };
            Assert.AreEqual(FirstRunStep.Wait, AppFirstRun.Next(facts), "the headquarters screen may still come");
            facts.HeldSeconds = AppFirstRun.HoldSeconds;
            Assert.AreEqual(FirstRunStep.None, AppFirstRun.Next(facts), "bounded: the game goes on");
            facts.HeldSeconds = 0f;
            facts.HeadquartersLoading = false;
            Assert.AreEqual(FirstRunStep.None, AppFirstRun.Next(facts));
            facts.HeadquartersDue = true;
            Assert.AreEqual(FirstRunStep.Headquarters, AppFirstRun.Next(facts));
        }

        [Test]
        public void TheWaitCard_StandsForEveryWaitOnTheServer_AndNoOtherStep()
        {
            foreach (var step in (FirstRunStep[])System.Enum.GetValues(typeof(FirstRunStep)))
            {
                var waits = step == FirstRunStep.WaitSignIn || step == FirstRunStep.WaitSetup || step == FirstRunStep.Wait;
                Assert.AreEqual(waits, AppFirstRun.ShowsWait(step), step.ToString());
                if (waits)
                    Assert.IsFalse(AppFirstRun.OpensCard(step), step + " opens no card of its own");
            }
        }

        [Test]
        public void AnOpenScreen_BlocksEverything()
        {
            var facts = Map();
            facts.CompanyDue = true;
            facts.OverlayOpen = true;
            Assert.AreEqual(FirstRunStep.None, AppFirstRun.Next(facts), "the name screen (or anything) is open: nothing over it");
        }

        [Test]
        public void TheWelcomeStillComesBeforeTheName_WhileFirebaseStarts()
        {
            var facts = Map();
            facts.WelcomePending = true;
            facts.CompanyDue = true;
            Assert.AreEqual(FirstRunStep.WaitWelcome, AppFirstRun.Next(facts));
        }

        /// <summary>
        /// iOS run (22 Dec): Hatay was selected by a map tap in the gap between the welcome and the name screen (first
        /// setup reading) and its city panel stayed behind the name, headquarters and guide cards.
        /// </summary>
        [Test]
        public void MapTaps_AreHeldWhileTheFirstRunWaitsOrOpensACard()
        {
            foreach (var step in new[] { FirstRunStep.WaitWelcome, FirstRunStep.WaitSetup, FirstRunStep.Wait,
                         FirstRunStep.Welcome, FirstRunStep.Company, FirstRunStep.Guide })
                Assert.IsTrue(AppFirstRun.HoldsMapTaps(step, false, false), step.ToString());
            Assert.IsTrue(AppFirstRun.HoldsMapTaps(FirstRunStep.WaitSetup, false, false), "the reported gap: setup reading, no card yet");
            Assert.IsFalse(AppFirstRun.HoldsMapTaps(FirstRunStep.None, false, false), "first run done: the map is the player's");
            Assert.IsFalse(AppFirstRun.HoldsMapTaps(FirstRunStep.None, true, true), "the headquarters screen chooses with map taps");
            Assert.IsFalse(AppFirstRun.HoldsMapTaps(FirstRunStep.Headquarters, false, false), "it opens this frame and takes the taps");
            Assert.IsTrue(AppFirstRun.HoldsMapTaps(FirstRunStep.None, false, true), "its done card: no city panel behind it");
        }

        [Test]
        public void EveryFirstRunCard_ClearsTheSelectedCityFirst()
        {
            Assert.IsTrue(AppFirstRun.OpensCard(FirstRunStep.Welcome));
            Assert.IsTrue(AppFirstRun.OpensCard(FirstRunStep.Company));
            Assert.IsTrue(AppFirstRun.OpensCard(FirstRunStep.Headquarters));
            Assert.IsTrue(AppFirstRun.OpensCard(FirstRunStep.Guide), "the addendum: Hatay's panel behind the guide");
            Assert.IsFalse(AppFirstRun.OpensCard(FirstRunStep.None));
            Assert.IsFalse(AppFirstRun.OpensCard(FirstRunStep.Wait));
            Assert.IsFalse(AppFirstRun.OpensCard(FirstRunStep.WaitSetup));
        }

        /// <summary>
        /// Owner's run of 36ee2fe: "Continue as guest", then straight to the guide; no name or headquarters screen. The
        /// welcome had closed, the session had not reached first setup (Step Idle: no company read yet), so nothing
        /// held the guide. The first run waits for the session, at most the bound, as for the welcome and the setup.
        /// </summary>
        [Test]
        public void ASignInOnItsWay_HoldsTheGuide_WithABound()
        {
            var facts = Map();
            facts.SignInPending = true;
            Assert.AreEqual(FirstRunStep.WaitSignIn, AppFirstRun.Next(facts), "the device case: no setup state yet, no guide");
            facts.HeadquartersDue = true;
            Assert.AreEqual(FirstRunStep.WaitSignIn, AppFirstRun.Next(facts), "nor the headquarters");
            facts.SignInHeldSeconds = AppFirstRun.SignInHoldSeconds - 0.01f;
            Assert.AreEqual(FirstRunStep.WaitSignIn, AppFirstRun.Next(facts));
            Assert.AreEqual(AppFirstRun.WelcomeHoldSeconds, AppFirstRun.SignInHoldSeconds, "the same 20 s bound");
            facts.SignInHeldSeconds = AppFirstRun.SignInHoldSeconds;
            facts.HeadquartersDue = false;
            Assert.AreEqual(FirstRunStep.Guide, AppFirstRun.Next(facts), "past the bound the guide still comes");

            facts = Map();
            facts.SignInPending = true;
            facts.WelcomeDue = true;
            Assert.AreEqual(FirstRunStep.Welcome, AppFirstRun.Next(facts), "the welcome back (a failed sign-in) comes first");
            facts = Map();
            facts.SignInPending = true;
            facts.OverlayOpen = true;
            Assert.AreEqual(FirstRunStep.None, AppFirstRun.Next(facts));
            Assert.IsTrue(AppFirstRun.HoldsMapTaps(FirstRunStep.WaitSignIn, false, false), "no city selected meanwhile");
        }

        /// <summary>
        /// A sign-in slower than the bound: the guide comes, then the session lands and there is no company. The name
        /// screen never opens over the guide, and comes as soon as the guide closes; then setup, the headquarters.
        /// (AppMoments marks the guide checked once it opened, so GuideDue is false after it.)
        /// </summary>
        [Test]
        public void ASessionAfterTheGuide_WithoutACompany_TheNameComesWhenTheGuideCloses()
        {
            var facts = Map();
            facts.SignInPending = true;
            facts.SignInHeldSeconds = AppFirstRun.SignInHoldSeconds;
            Assert.AreEqual(FirstRunStep.Guide, AppFirstRun.Next(facts), "past the bound the guide opens");

            // The session reaches setup while the guide is open: no company, the name is due.
            facts.SignInPending = false;
            facts.CompanyDue = true;
            facts.HeadquartersDue = true;
            facts.OverlayOpen = true;
            Assert.AreEqual(FirstRunStep.None, AppFirstRun.Next(facts), "nothing over the open guide");

            facts.OverlayOpen = false;
            facts.GuideDue = false;
            Assert.AreEqual(FirstRunStep.Company, AppFirstRun.Next(facts), "the guide closed: the name screen");

            facts.CompanyDue = false;
            facts.SetupPending = true;
            Assert.AreEqual(FirstRunStep.WaitSetup, AppFirstRun.Next(facts), "the company is being set up");
            facts.SetupPending = false;
            Assert.AreEqual(FirstRunStep.Headquarters, AppFirstRun.Next(facts), "then the headquarters");
            facts.HeadquartersDue = false;
            Assert.AreEqual(FirstRunStep.None, AppFirstRun.Next(facts), "the guide is not shown twice");
        }

        [Test]
        public void SignInPending_UntilFirstSetupHasTheSession()
        {
            Assert.IsTrue(AppMoments.SignInPending(true, CompanySetupStep.Idle), "the welcome closed, no session at setup yet");
            Assert.IsFalse(AppMoments.SignInPending(true, CompanySetupStep.EnsureIdentity), "setup has it: its own hold takes over");
            Assert.IsFalse(AppMoments.SignInPending(true, CompanySetupStep.NeedName));
            Assert.IsFalse(AppMoments.SignInPending(false, CompanySetupStep.Idle), "no sign-in chosen (the demo, a later launch)");
        }

        /// <summary>
        /// Owner's run of 36ee2fe: no anonymous user reached the Auth emulator, yet the welcome closed as seen and the
        /// guide came. A failed sign-in (guest, Apple or Google) keeps the welcome, unseen, with "Giriş yapılamadı.
        /// Tekrar dene." (shell.account.sign_in_failed, en/tr/de); only the demo build without Firebase closes it.
        /// </summary>
        [Test]
        public void AFailedSignIn_KeepsTheWelcomeWithTheRetryLine()
        {
            Assert.AreEqual(WelcomeAfterSignIn.StayWithError, AppFirstRun.AfterWelcomeSignIn(true, AccountSignInOutcome.Failed),
                "the guest's anonymous sign-in failed");
            Assert.AreEqual(WelcomeAfterSignIn.StayWithError, AppFirstRun.AfterWelcomeSignIn(true, AccountSignInOutcome.Cancelled),
                "nobody cancels a guest: treat as failed");
            Assert.AreEqual(WelcomeAfterSignIn.Close, AppFirstRun.AfterWelcomeSignIn(true, AccountSignInOutcome.SignedIn));
            Assert.AreEqual(WelcomeAfterSignIn.CloseWithoutSession, AppFirstRun.AfterWelcomeSignIn(true, AccountSignInOutcome.Unavailable),
                "the demo without Firebase plays on as before");

            Assert.AreEqual(WelcomeAfterSignIn.StayWithError, AppFirstRun.AfterWelcomeSignIn(false, AccountSignInOutcome.Failed));
            Assert.AreEqual(WelcomeAfterSignIn.StayWithError, AppFirstRun.AfterWelcomeSignIn(false, AccountSignInOutcome.Unavailable));
            Assert.AreEqual(WelcomeAfterSignIn.StayQuiet, AppFirstRun.AfterWelcomeSignIn(false, AccountSignInOutcome.Cancelled));
            Assert.AreEqual(WelcomeAfterSignIn.Close, AppFirstRun.AfterWelcomeSignIn(false, AccountSignInOutcome.SignedIn));
            Assert.AreEqual(WelcomeAfterSignIn.Close, AppFirstRun.AfterWelcomeSignIn(false, AccountSignInOutcome.Linked));
        }

        [Test]
        public void SetupPending_FromTheSetupState()
        {
            Assert.IsFalse(AppMoments.SetupPending(CompanySetupStep.Idle, false), "no session (the demo)");
            Assert.IsFalse(AppMoments.SetupPending(CompanySetupStep.Done, false));
            Assert.IsFalse(AppMoments.SetupPending(CompanySetupStep.NeedName, true), "the name screen, not a hold");
            Assert.IsFalse(AppMoments.SetupPending(CompanySetupStep.InitializeEconomy, true), "failed: Try again on the name screen");
            Assert.IsTrue(AppMoments.SetupPending(CompanySetupStep.ReadCompany, false));
            Assert.IsTrue(AppMoments.SetupPending(CompanySetupStep.ProvisionFacility, false));
        }
    }
}
