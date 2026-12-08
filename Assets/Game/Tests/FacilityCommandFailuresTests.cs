using LogistiCore.Backend;
using LogistiCore.Facility;
using LogistiCore.Localization;
using NUnit.Framework;

namespace LogistiCore.Tests
{
    /// <summary>
    /// A session-gate refusal (ConnectionHold with no code: the connection is not approved, nothing was sent) reaches the
    /// build and staff screens as the live-commands hold, the same copy as the invoker's LIVE_HOLD, not the generic line.
    /// </summary>
    public sealed class FacilityCommandFailuresTests
    {
        [Test]
        public void Code_PrefersTheBackendCode_ThenTheHold_ThenLostOrUnavailable()
        {
            Assert.AreEqual("FACILITY_QUEUE_BUSY", FacilityCommandFailures.Code(ClientCallableFault.NonRetryableCommand, "FACILITY_QUEUE_BUSY", false));
            Assert.AreEqual("LIVE_HOLD", FacilityCommandFailures.Code(ClientCallableFault.ConnectionHold, "LIVE_HOLD", false));
            Assert.AreEqual(FacilityCommandFailures.LiveHoldCode, FacilityCommandFailures.Code(ClientCallableFault.ConnectionHold, "", false), "gate refusal");
            Assert.AreEqual(FacilityCommandFailures.LiveHoldCode, FacilityCommandFailures.Code(ClientCallableFault.ConnectionHold, null, false));
            Assert.AreEqual(FacilityCommandFailures.ResponseLostCode, FacilityCommandFailures.Code(ClientCallableFault.Timeout, "", true));
            Assert.AreEqual(FacilityCommandFailures.UnavailableCode, FacilityCommandFailures.Code(ClientCallableFault.TransportDisabled, "", false));
            Assert.AreEqual(FacilityCommandFailures.UnavailableCode, FacilityCommandFailures.Code(ClientCallableFault.MissingAuth, "", false));
        }

        [Test]
        public void BuildPanel_ShowsTheHoldForASessionGateRefusal()
        {
            FacilityBuildCommandKind[] kinds = { FacilityBuildCommandKind.Place, FacilityBuildCommandKind.Cancel, FacilityBuildCommandKind.Claim };
            for (var i = 0; i < kinds.Length; i++)
            {
                var refused = new FacilityBuildCommandResult(kinds[i], ClientCallableFault.ConnectionHold, "", "S-3", false);
                var result = FacilityBuildPanelAdapter.ToResult(refused);
                Assert.IsFalse(result.Ok, kinds[i].ToString());
                Assert.AreEqual("LIVE_HOLD", result.ErrorCode, kinds[i].ToString());
                Assert.AreEqual(OpsContent.ErrorLiveHold, result.MessageKey, kinds[i] + ": the hold copy, not the generic line");
            }

            // The other paths are unchanged.
            var lost = FacilityBuildPanelAdapter.ToResult(new FacilityBuildCommandResult(FacilityBuildCommandKind.Place, ClientCallableFault.Timeout, "", "", true));
            Assert.AreEqual(FacilityBuildPanelAdapter.ResponseLostCode, lost.ErrorCode);
            var offline = FacilityBuildPanelAdapter.ToResult(new FacilityBuildCommandResult(FacilityBuildCommandKind.Place, ClientCallableFault.TransportDisabled, "", "", false));
            Assert.AreEqual(FacilityBuildPanelAdapter.UnavailableCode, offline.ErrorCode);
            Assert.IsTrue(FacilityBuildPanelAdapter.ToResult(new FacilityBuildCommandResult(FacilityBuildCommandKind.Place, ClientCallableFault.None, "", "S-1", false)).Ok);
        }

        [Test]
        public void StaffCommands_ShowTheHoldForASessionGateRefusal()
        {
            var refused = FacilityCommandFailures.StaffResult(new ClientCommandOutcome(ClientCallableFault.ConnectionHold, default, "", 0));
            Assert.IsFalse(refused.Ok);
            Assert.AreEqual("LIVE_HOLD", refused.ErrorCode);
            Assert.AreEqual(OpsContent.ErrorLiveHold, refused.MessageKey);

            var held = FacilityCommandFailures.StaffResult(new ClientCommandOutcome(ClientCallableFault.ConnectionHold, default, "LIVE_HOLD", 0));
            Assert.AreEqual(OpsContent.ErrorLiveHold, held.MessageKey, "the invoker's hold too");

            var limit = FacilityCommandFailures.StaffResult(new ClientCommandOutcome(ClientCallableFault.NonRetryableCommand, default, "STAFF_LIMIT_REACHED", 1));
            Assert.AreEqual("STAFF_LIMIT_REACHED", limit.ErrorCode, "backend codes pass through");

            var lost = FacilityCommandFailures.StaffResult(new ClientCommandOutcome(ClientCallableFault.Timeout, default, "", 1));
            Assert.AreEqual(FacilityCommandFailures.ResponseLostCode, lost.ErrorCode, "a lost hire may have applied");

            Assert.IsTrue(FacilityCommandFailures.StaffResult(new ClientCommandOutcome(ClientCallableFault.None, default, "", 1)).Ok);
        }
    }
}
