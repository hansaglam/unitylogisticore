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
        public void SetupUnderWay_HoldsTheHeadquartersAndTheGuide_WithABound()
        {
            var facts = Map();
            facts.SetupPending = true;
            facts.HeadquartersDue = true;
            Assert.AreEqual(FirstRunStep.WaitSetup, AppFirstRun.Next(facts));
            facts.SetupHeldSeconds = AppFirstRun.SetupHoldSeconds;
            Assert.AreEqual(FirstRunStep.Guide, AppFirstRun.Next(facts), "past the bound the guide comes, never the headquarters before the economy");
            facts.SetupPending = false;
            Assert.AreEqual(FirstRunStep.Headquarters, AppFirstRun.Next(facts));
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

        [Test]
        public void SignInPending_UntilFirstSetupHasTheSession()
        {
            Assert.IsTrue(AppMoments.SignInPending(true, CompanySetupStep.Idle), "the welcome closed, no session at setup yet");
            Assert.IsFalse(AppMoments.SignInPending(true, CompanySetupStep.EnsureIdentity), "setup has it: its own hold takes over");
            Assert.IsFalse(AppMoments.SignInPending(true, CompanySetupStep.NeedName));
            Assert.IsFalse(AppMoments.SignInPending(false, CompanySetupStep.Idle), "no sign-in chosen (the demo, a later launch)");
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
