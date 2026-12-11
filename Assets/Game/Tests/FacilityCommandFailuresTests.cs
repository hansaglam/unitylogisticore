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
        public void AConfirmedClaim_CarriesTheBackendXpAndLevel_ForTheRewardPopup()
        {
            var claim = new ClientFacilityClaimResult("S-2", "2026-12-13T10:00:00.000Z", 30, 4, "op-1");
            var result = FacilityBuildPanelAdapter.ToResult(new FacilityBuildCommandResult(FacilityBuildCommandKind.Claim, ClientCallableFault.None, "", "S-2", false, claim: claim));
            Assert.IsTrue(result.Ok);
            Assert.IsTrue(result.HasClaimReward, "the panel shows \"construction complete\"");
            Assert.AreEqual(30, result.XpGained);
            Assert.AreEqual(4, result.LevelAfter);
            Assert.AreEqual(FacilityBuildPanelAdapter.UnknownLevel, result.LevelBefore, "no top-bar level given: no level-up");
            var withTopBar = FacilityBuildPanelAdapter.ToResult(new FacilityBuildCommandResult(FacilityBuildCommandKind.Claim, ClientCallableFault.None, "", "S-2", false, claim: claim), 3);
            Assert.AreEqual(3, withTopBar.LevelBefore, "the top bar's last level is the level before");
            Assert.AreEqual(4, withTopBar.LevelAfter);

            // Place and cancel stay plain successes; a refused claim stays a failure with no reward.
            Assert.IsFalse(FacilityBuildPanelAdapter.ToResult(new FacilityBuildCommandResult(FacilityBuildCommandKind.Place, ClientCallableFault.None, "", "S-1", false)).HasClaimReward);
            Assert.IsFalse(FacilityBuildPanelAdapter.ToResult(new FacilityBuildCommandResult(FacilityBuildCommandKind.Cancel, ClientCallableFault.None, "", "S-1", false)).HasClaimReward);
            var refused = FacilityBuildPanelAdapter.ToResult(new FacilityBuildCommandResult(FacilityBuildCommandKind.Claim, ClientCallableFault.Refused, "CONSTRUCTION_NOT_FINISHED", "S-2", false));
            Assert.IsFalse(refused.Ok);
            Assert.IsFalse(refused.HasClaimReward);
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
