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
