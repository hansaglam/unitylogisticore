using LogistiCore.Backend;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.UI;
using NUnit.Framework;

namespace LogistiCore.Tests
{
    /// <summary>
    /// While live commands are on hold the client refuses every command with LIVE_HOLD. Each surface that shows
    /// a command error (build place/claim/cancel, staff, contract accept) names the hold instead of the generic
    /// "Something went wrong. Try again."
    /// </summary>
    public sealed class LiveHoldMessageTests
    {
        const string LiveHold = "LIVE_HOLD";

        [Test]
        public void LiveHold_HasItsOwnCopyInEveryLanguage()
        {
            Assert.AreEqual("errors.live_hold", OpsContent.ErrorLiveHold);
            CollectionAssert.Contains(OpsContent.Keys, OpsContent.ErrorLiveHold);
            var found = false;
            for (var i = 0; i < OpsContent.Lines.Length; i++)
            {
                var line = OpsContent.Lines[i];
                if (line.Key != OpsContent.ErrorLiveHold)
                    continue;
                found = true;
                Assert.AreEqual("Live commands are off (test mode)", line.English);
                Assert.AreEqual("Canlı komutlar kapalı (test modu)", line.Turkish);
                Assert.AreEqual("Live-Befehle sind aus (Testmodus)", line.German);
            }

            Assert.IsTrue(found);
        }

        [Test]
        public void BuildIntents_MapLiveHoldToTheHoldLine()
        {
            // Place, claim and cancel all report FacilityBuildResult.MessageKey.
            Assert.AreEqual(OpsContent.ErrorLiveHold, ClientCallableErrors.MessageKey(LiveHold));
            Assert.AreEqual(OpsContent.ErrorLiveHold, FacilityBuildResult.Failure(LiveHold).MessageKey);
            Assert.AreNotEqual(OpsContent.BuildError, FacilityBuildResult.Failure(LiveHold).MessageKey);
        }

        [Test]
        public void ClaimUnderLiveHold_ReachesThePanelAsTheHoldLine()
        {
            // The facility command session reports a LIVE_HOLD refusal as ConnectionHold with details code
            // LIVE_HOLD (ClientFacilitySessions.MapFailure); the panel adapter passes the code on.
            FacilityBuildCommandKind[] kinds = { FacilityBuildCommandKind.Place, FacilityBuildCommandKind.Cancel, FacilityBuildCommandKind.Claim };
            for (var i = 0; i < kinds.Length; i++)
            {
                var command = new FacilityBuildCommandResult(kinds[i], ClientCallableFault.ConnectionHold, LiveHold, "S-3", false);
                Assert.AreEqual(OpsContent.ErrorLiveHold, command.MessageKey, kinds[i].ToString());
                var result = FacilityBuildPanelAdapter.ToResult(command);
                Assert.IsFalse(result.Ok, kinds[i].ToString());
                Assert.AreEqual(OpsContent.ErrorLiveHold, result.MessageKey, kinds[i].ToString());
            }
        }

        [Test]
        public void StaffAndContracts_MapLiveHoldToTheHoldLine()
        {
            Assert.AreEqual(OpsContent.ErrorLiveHold, FacilityStaffResult.Failure(LiveHold).MessageKey);
            Assert.AreEqual(OpsContent.ErrorLiveHold, OpsContent.CommandErrorKey(LiveHold));
            Assert.AreNotEqual(OpsContent.JobsAcceptUnavailable, OpsContent.CommandErrorKey(LiveHold));
            // Other codes keep their lines.
            Assert.AreEqual(OpsContent.JobsAcceptUnavailable, OpsContent.CommandErrorKey("SOMETHING_ELSE"));
        }
    }
}
