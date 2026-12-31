using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Map;
using NUnit.Framework;

namespace LogistiCore.Tests
{
    /// <summary>
    /// First setup (owner, 22 Dec, second round): sign-in → identity → company state → the name screen only without a
    /// company → createCompany → initializeCompanyEconomy → starter fleet and facility → done. Engine-free: the
    /// backend is two fake delegates.
    /// </summary>
    public sealed class MapCompanySetupTests
    {
        static readonly ClientBackendStatus Ready = new ClientBackendStatus(
            ClientBackendEnvironment.LocalEmulator, ClientConnectionDecision.ConnectToEmulator, ClientBackendPhase.Ready, "");

        readonly List<string> _calls = new List<string>();
        readonly List<string> _keys = new List<string>();
        readonly List<string> _names = new List<string>();
        readonly Queue<Action<ClientSetupReadOutcome>> _reads = new Queue<Action<ClientSetupReadOutcome>>();
        readonly Queue<Action<ClientCommandOutcome>> _commands = new Queue<Action<ClientCommandOutcome>>();
        double _now;

        [SetUp]
        public void SetUp()
        {
            MapCompanySetup.ResetForTests();
            _calls.Clear();
            _keys.Clear();
            _names.Clear();
            _reads.Clear();
            _commands.Clear();
            _now = 100d;
            MapCompanySetup.Clock = () => _now;
            MapCompanySetup.Refresh = () => { };
            MapCompanySetup.Read = (callable, done) =>
            {
                _calls.Add(callable);
                _reads.Enqueue(done);
            };
            MapCompanySetup.Command = (callable, key, name, done) =>
            {
                _calls.Add(callable);
                _keys.Add(key);
                _names.Add(name);
                _commands.Enqueue(done);
            };
        }

        [TearDown]
        public void TearDown()
        {
            MapCompanySetup.ResetForTests();
        }

        static ClientSetupReadOutcome ReadOk(object result)
        {
            return new ClientSetupReadOutcome(ClientCallableFault.None, new ClientEnvelope(1, "2026-12-22T10:00:00.000Z", result));
        }

        static ClientCommandOutcome CommandOk(object result = null)
        {
            return new ClientCommandOutcome(ClientCallableFault.None,
                new ClientEnvelope(1, "2026-12-22T10:00:00.000Z", result ?? new Dictionary<string, object>()), "", 1);
        }

        static ClientCommandOutcome Rejected(string code)
        {
            return new ClientCommandOutcome(ClientCallableErrors.FromDetailsCode(code), default, code, 1);
        }

        static Dictionary<string, object> Identity => new Dictionary<string, object>
        {
            { "playerId", "uid-1" }, { "schemaVersion", 1L }, { "identityStatus", "active" }
        };

        static Dictionary<string, object> NoCompany => new Dictionary<string, object> { { "hasCompany", false } };

        static Dictionary<string, object> Company(bool economyReady) => new Dictionary<string, object>
        {
            { "hasCompany", true }, { "companyId", "co_1" }, { "name", "Anka Lojistik" },
            { "bootstrapStatus", economyReady ? "economy_ready" : "foundation_pending_economy" }, { "economyReady", economyReady }
        };

        static Dictionary<string, object> Flag(string flag, bool ready) => new Dictionary<string, object>
        {
            { "hasCompany", true }, { "economyReady", true }, { flag, ready }
        };

        /// <summary>getMyStart's answer: the fleet and the facility only once there is a company with an economy.</summary>
        static Dictionary<string, object> Start(object company, object fleet = null, object facility = null) => new Dictionary<string, object>
        {
            { "identity", Identity }, { "company", company }, { "fleet", fleet }, { "facility", facility }
        };

        void ReplyRead(object result) => _reads.Dequeue()(ReadOk(result));
        void ReplyCommand(ClientCommandOutcome outcome) => _commands.Dequeue()(outcome);

        // ----- The plan (pure) -----

        [Test]
        public void Plan_FollowsTheContractOrder()
        {
            var facts = new MapCompanySetupFacts();
            Assert.AreEqual(CompanySetupStep.Idle, MapCompanySetupPlan.Next(facts), "no session: nothing");
            facts.Signed = true;
            Assert.AreEqual(CompanySetupStep.ReadStart, MapCompanySetupPlan.Next(facts), "everything at once");
            facts.IdentityDone = true;
            Assert.AreEqual(CompanySetupStep.ReadCompany, MapCompanySetupPlan.Next(facts), "what is unknown again is read by itself");
            facts.CompanyKnown = true;
            Assert.AreEqual(CompanySetupStep.NeedName, MapCompanySetupPlan.Next(facts), "no company: the name screen");
            facts.NameGiven = true;
            Assert.AreEqual(CompanySetupStep.CreateCompany, MapCompanySetupPlan.Next(facts));
            facts.HasCompany = true;
            Assert.AreEqual(CompanySetupStep.InitializeEconomy, MapCompanySetupPlan.Next(facts), "createCompany never readies the economy");
            facts.EconomyReady = true;
            Assert.AreEqual(CompanySetupStep.ReadFleet, MapCompanySetupPlan.Next(facts));
            facts.FleetKnown = true;
            Assert.AreEqual(CompanySetupStep.ProvisionFleet, MapCompanySetupPlan.Next(facts));
            facts.FleetReady = true;
            Assert.AreEqual(CompanySetupStep.ReadFacility, MapCompanySetupPlan.Next(facts));
            facts.FacilityKnown = true;
            Assert.AreEqual(CompanySetupStep.ProvisionFacility, MapCompanySetupPlan.Next(facts));
            facts.FacilityReady = true;
            Assert.AreEqual(CompanySetupStep.Done, MapCompanySetupPlan.Next(facts));
        }

        [Test]
        public void Plan_AnExistingCompanyNeverAsksForAName()
        {
            var facts = new MapCompanySetupFacts
            {
                Signed = true, IdentityDone = true, CompanyKnown = true, HasCompany = true, EconomyReady = true,
                FleetKnown = true, FleetReady = true, FacilityKnown = true, FacilityReady = true
            };
            Assert.AreEqual(CompanySetupStep.Done, MapCompanySetupPlan.Next(facts));
            facts.NameGiven = false;
            facts.EconomyReady = false;
            Assert.AreEqual(CompanySetupStep.InitializeEconomy, MapCompanySetupPlan.Next(facts), "a company without an economy: no name screen");
        }

        [Test]
        public void Plan_StepsMapToTheirCallables()
        {
            Assert.AreEqual("getMyStart", MapCompanySetupPlan.Callable(CompanySetupStep.ReadStart));
            Assert.AreEqual("getMyCompanyState", MapCompanySetupPlan.Callable(CompanySetupStep.ReadCompany));
            Assert.AreEqual("createCompany", MapCompanySetupPlan.Callable(CompanySetupStep.CreateCompany));
            Assert.AreEqual("initializeCompanyEconomy", MapCompanySetupPlan.Callable(CompanySetupStep.InitializeEconomy));
            Assert.AreEqual("getMyFleetState", MapCompanySetupPlan.Callable(CompanySetupStep.ReadFleet));
            Assert.AreEqual("provisionCompanyStarterFleet", MapCompanySetupPlan.Callable(CompanySetupStep.ProvisionFleet));
            Assert.AreEqual("getMyFacilityState", MapCompanySetupPlan.Callable(CompanySetupStep.ReadFacility));
            Assert.AreEqual("provisionCompanyStarterFacility", MapCompanySetupPlan.Callable(CompanySetupStep.ProvisionFacility));
            Assert.AreEqual("", MapCompanySetupPlan.Callable(CompanySetupStep.NeedName));
            foreach (CompanySetupStep step in Enum.GetValues(typeof(CompanySetupStep)))
            {
                Assert.IsFalse(MapCompanySetupPlan.IsRead(step) && MapCompanySetupPlan.IsCommand(step), step.ToString());
                if (MapCompanySetupPlan.IsCommand(step))
                    Assert.IsTrue(ClientCommandAuthorization.IsEmulatorFirstRunCallable(MapCompanySetupPlan.Callable(step)), step + " is a first-setup command");
            }
        }

        // ----- The run -----

        [Test]
        public void NewGuest_NameThenEveryCommandOnce_InOrder()
        {
            MapCompanySetup.HandleAuth("uid-1", Ready);
            CollectionAssert.AreEqual(new[] { "getMyStart" }, _calls);
            Assert.IsTrue(MapCompanySetup.Running);
            ReplyRead(Start(NoCompany));
            Assert.AreEqual(CompanySetupStep.NeedName, MapCompanySetup.Step);
            Assert.IsTrue(MapCompanySetup.NeedsPlayer);
            Assert.IsFalse(MapCompanySetup.Running);
            Assert.AreEqual(1, _calls.Count, "one read, and nothing goes out before the name");

            Assert.IsTrue(MapCompanySetup.SubmitName("  Yıldız Lojistik  "));
            Assert.AreEqual("createCompany", _calls[1]);
            Assert.AreEqual("Yıldız Lojistik", _names[0], "trimmed only");
            Assert.IsFalse(MapCompanySetup.SubmitName("again"), "one at a time");
            ReplyCommand(CommandOk(new Dictionary<string, object> { { "name", "Yıldız Lojistik" }, { "economyReady", false } }));
            Assert.AreEqual("Yıldız Lojistik", MapCompanySetup.CompanyName);

            Assert.AreEqual("initializeCompanyEconomy", _calls[2]);
            ReplyCommand(CommandOk());
            Assert.AreEqual("provisionCompanyStarterFleet", _calls[3], "a new company has no fleet: no read first");
            ReplyCommand(CommandOk());
            Assert.AreEqual("provisionCompanyStarterFacility", _calls[4]);
            ReplyCommand(CommandOk());

            Assert.AreEqual(CompanySetupStep.Done, MapCompanySetup.Step);
            Assert.IsTrue(MapCompanySetup.Done);
            Assert.IsTrue(MapCompanySetup.Finished);
            Assert.IsFalse(MapCompanySetup.Running);
            Assert.AreEqual(5, _calls.Count);
            Assert.AreEqual(4, new HashSet<string>(_keys).Count, "each command its own key");
        }

        /// <summary>
        /// Device run of b2eae55: after setup the Company screen showed "Tırlar –" and "Şoförler –". The reads from
        /// sign-in ran before the company existed; setup's end must ask them again (fleet, facility, city, economy).
        /// </summary>
        [Test]
        public void Done_AsksTheChangedReadsAgain_Once()
        {
            var refreshes = 0;
            MapCompanySetup.Refresh = () => refreshes++;
            MapCompanySetup.HandleAuth("uid-1", Ready);
            ReplyRead(Start(NoCompany));
            MapCompanySetup.SubmitName("Deneme Kargo");
            ReplyCommand(CommandOk(new Dictionary<string, object> { { "name", "Deneme Kargo" }, { "economyReady", false } }));
            ReplyCommand(CommandOk());
            ReplyCommand(CommandOk());
            Assert.AreEqual(0, refreshes, "not before the last step");
            Assert.AreEqual("provisionCompanyStarterFacility", _calls[_calls.Count - 1]);
            ReplyCommand(CommandOk());
            Assert.IsTrue(MapCompanySetup.Done);
            Assert.AreEqual(1, refreshes, "after the starter fleet and facility");
            MapCompanySetup.HandleAuth("uid-1", Ready);
            MapCompanySetup.TryRefresh();
            Assert.AreEqual(1, refreshes, "once per session");
        }

        /// <summary>
        /// Played on the local server (27 Dec): "Operations could not be loaded" stood in red beside the name screen, and until the
        /// next slow try after it. A player who is founding the company has none to load.
        /// </summary>
        [Test]
        public void WhileFounding_TheMapFooterReportsNoFailure()
        {
            MapOperationStrip.ClearOverride();
            MapCompanyStore.TryApplyTrusted(default);
            Assert.IsTrue(MapRoadDeliveryStore.TryApplyTrusted(MapRoadDeliverySnapshot.Error()));
            Assert.AreEqual(MapOperationStatus.Error, MapOperationStrip.Current.Status, "a list that failed is said");
            try
            {
                MapCompanySetup.HandleAuth("uid-1", Ready);
                Assert.IsFalse(MapOperationStrip.Founding(MapCompanySetup.Step), "who the player is, is not known yet");
                ReplyRead(Start(NoCompany));
                Assert.AreEqual(CompanySetupStep.NeedName, MapCompanySetup.Step);
                Assert.AreEqual(MapOperationStatus.Unconfigured, MapOperationStrip.Current.Status, "no chip beside the name screen");
                MapCompanySetup.SubmitName("Deneme Kargo");
                while (_commands.Count > 0)
                {
                    Assert.AreEqual(MapOperationStatus.Unconfigured, MapOperationStrip.Current.Status, MapCompanySetup.Step.ToString());
                    ReplyCommand(CommandOk(new Dictionary<string, object> { { "name", "Deneme Kargo" }, { "economyReady", false } }));
                }

                Assert.IsTrue(MapCompanySetup.Done);
                Assert.IsFalse(MapOperationStrip.Founding(MapCompanySetup.Step), "from now on the footer tells the truth again");
            }
            finally
            {
                MapRoadDeliveryStore.ClearTrusted();
                MapCompanyStore.ClearTrusted();
                MapOperationStrip.ClearOverride();
            }
        }

        [Test]
        public void ExistingPlayer_SkipsTheNameAndSendsNothing()
        {
            MapCompanySetup.HandleAuth("uid-1", Ready);
            ReplyRead(Start(Company(true), Flag("starterFleetReady", true), Flag("facilityReady", true)));
            CollectionAssert.AreEqual(new[] { "getMyStart" }, _calls, "one read is the whole start");
            Assert.AreEqual(CompanySetupStep.Done, MapCompanySetup.Step);
            Assert.AreEqual(0, _keys.Count, "no command");
            Assert.AreEqual("Anka Lojistik", MapCompanySetup.CompanyName);
            Assert.IsFalse(MapCompanySetup.NeedsPlayer);

            MapCompanySetup.HandleAuth("uid-1", Ready);
            Assert.AreEqual(1, _calls.Count, "the same user again: nothing more");
        }

        [Test]
        public void HalfSetUpCompany_ResumesWhereTheBackendSays()
        {
            MapCompanySetup.HandleAuth("uid-1", Ready);
            ReplyRead(Start(Company(false)));
            Assert.AreEqual("initializeCompanyEconomy", _calls[1], "a company without an economy: no name screen");
            ReplyCommand(CommandOk());
            Assert.AreEqual("getMyFleetState", _calls[2], "an older company may have its fleet: read first");
            ReplyRead(Flag("starterFleetReady", true));
            Assert.AreEqual("getMyFacilityState", _calls[3]);
            ReplyRead(Flag("facilityReady", false));
            Assert.AreEqual("provisionCompanyStarterFacility", _calls[4]);
            ReplyCommand(CommandOk());
            Assert.IsTrue(MapCompanySetup.Done);
        }

        [Test]
        public void AStartThatCannotBeRead_SaysNothing_AndAPartThatCannotIsReadByItself()
        {
            MapCompanySetup.HandleAuth("uid-1", Ready);
            var noIdentity = Start(Company(true), Flag("starterFleetReady", true), Flag("facilityReady", true));
            noIdentity["identity"] = null;
            ReplyRead(noIdentity);
            Assert.AreEqual(CompanySetupStep.ReadStart, MapCompanySetup.Step, "read again later, as any failed read");
            Assert.IsTrue(MapCompanySetup.OutOfReach);
            Assert.AreEqual("", MapCompanySetup.CompanyName);
            Assert.IsTrue(MapCompanySetup.RetryRead());
            ReplyRead(Start(null));
            Assert.AreEqual(CompanySetupStep.ReadStart, MapCompanySetup.Step, "no company part is not the same as no company");
            Assert.IsFalse(MapCompanySetup.NeedsPlayer, "never the name screen for a player who may have one");

            Assert.IsTrue(MapCompanySetup.RetryRead());
            ReplyRead(Start(Company(true), new Dictionary<string, object> { { "starterFleetReady", "yes" } }, Flag("facilityReady", true)));
            Assert.AreEqual("getMyFleetState", _calls[3], "only what is missing");
            ReplyRead(Flag("starterFleetReady", true));
            Assert.AreEqual(CompanySetupStep.Done, MapCompanySetup.Step);
            Assert.AreEqual(0, _keys.Count, "no command");
        }

        [Test]
        public void NameRejection_BackToTheNameScreenWithTheReason_AndANewKey()
        {
            MapCompanySetup.HandleAuth("uid-1", Ready);
            ReplyRead(Start(NoCompany));
            MapCompanySetup.SubmitName("Ab");
            ReplyCommand(Rejected("COMPANY_NAME_TOO_SHORT"));
            Assert.AreEqual(CompanySetupStep.NeedName, MapCompanySetup.Step);
            Assert.AreEqual("COMPANY_NAME_TOO_SHORT", MapCompanySetup.ErrorCode);
            Assert.IsFalse(MapCompanySetup.Failed, "not a failure: the player corrects the name");
            Assert.AreEqual(2, _calls.Count, "never re-sent by itself");

            MapCompanySetup.SubmitName("Abc Lojistik");
            Assert.AreEqual(3, _calls.Count);
            Assert.AreNotEqual(_keys[0], _keys[1], "a corrected name is a new intent");
            Assert.AreEqual("", MapCompanySetup.ErrorCode);

            foreach (var code in new[] { "COMPANY_NAME_TOO_LONG", "COMPANY_NAME_INVALID_CHARACTERS", "COMPANY_NAME_BLOCKED" })
                Assert.IsTrue(MapCompanySetupPlan.IsNameRejection(code), code);
            Assert.IsFalse(MapCompanySetupPlan.IsNameRejection("FAILED_PRECONDITION"));
            Assert.IsFalse(MapCompanySetupPlan.IsNameRejection("INVALID_ARGUMENT"));
        }

        [Test]
        public void CommandFailure_WaitsForTryAgain_ThenRereadsAndReusesTheKey()
        {
            MapCompanySetup.HandleAuth("uid-1", Ready);
            ReplyRead(Start(Company(false)));
            ReplyCommand(new ClientCommandOutcome(ClientCallableFault.Timeout, default, "", 1));
            Assert.IsTrue(MapCompanySetup.Failed);
            Assert.IsTrue(MapCompanySetup.NeedsPlayer);
            Assert.AreEqual(2, _calls.Count);
            _now += 1000d;
            MapCompanySetup.TryRefresh();
            MapCompanySetup.HandleAuth("uid-1", Ready);
            Assert.AreEqual(2, _calls.Count, "a command is never re-sent without the player");

            Assert.IsTrue(MapCompanySetup.Retry());
            Assert.AreEqual("getMyCompanyState", _calls[2], "try again reads the state first");
            ReplyRead(Company(false));
            Assert.AreEqual("initializeCompanyEconomy", _calls[3]);
            Assert.AreEqual(_keys[0], _keys[1], "the same intent keeps its key (a replay answers with the first result)");
            ReplyCommand(CommandOk());
            Assert.AreEqual("getMyFleetState", _calls[4]);
        }

        [Test]
        public void TryAgain_AfterTheCommandWentThrough_SendsItNoMore()
        {
            MapCompanySetup.HandleAuth("uid-1", Ready);
            ReplyRead(Start(Company(false)));
            ReplyCommand(new ClientCommandOutcome(ClientCallableFault.ServerUnavailable, default, "", 1));
            MapCompanySetup.Retry();
            ReplyRead(Company(true));
            Assert.AreEqual("getMyFleetState", _calls[3], "the economy is ready now: no second initialize");
        }

        [Test]
        public void FailedRead_GoesAgainOnlyAfterTheRetryTime()
        {
            MapCompanySetup.HandleAuth("uid-1", Ready);
            _reads.Dequeue()(new ClientSetupReadOutcome(ClientCallableFault.NetworkUnavailable, default));
            Assert.IsFalse(MapCompanySetup.Running, "a read waiting for its retry holds nothing");
            Assert.IsFalse(MapCompanySetup.NeedsPlayer);
            MapCompanySetup.TryRefresh();
            Assert.AreEqual(1, _calls.Count);
            _now += MapCompanySetup.RetrySeconds;
            MapCompanySetup.TryRefresh();
            Assert.AreEqual(2, _calls.Count);
            Assert.AreEqual("getMyStart", _calls[1]);
        }

        [Test]
        public void OutOfReach_FromAFailedReadToTheNextAnswer_AndTryAgainGoesAtOnce()
        {
            Assert.IsFalse(MapCompanySetup.RetryRead(), "nobody is signed in");
            MapCompanySetup.HandleAuth("uid-1", Ready);
            Assert.IsFalse(MapCompanySetup.OutOfReach, "on its way: nothing failed yet");
            Assert.IsFalse(MapCompanySetup.RetryRead(), "one read at a time");
            _reads.Dequeue()(new ClientSetupReadOutcome(ClientCallableFault.NetworkUnavailable, default));
            Assert.IsTrue(MapCompanySetup.OutOfReach);

            Assert.IsTrue(MapCompanySetup.RetryRead(), "the player's tap does not wait for the retry time");
            Assert.AreEqual(2, _calls.Count);
            Assert.IsTrue(MapCompanySetup.OutOfReach, "still, until something answers");
            _reads.Dequeue()(new ClientSetupReadOutcome(ClientCallableFault.NetworkUnavailable, default));
            Assert.AreEqual(2, _calls.Count, "no loop: the next one waits again");
            Assert.IsTrue(MapCompanySetup.RetryRead());
            ReplyRead(Start(Company(true)));
            Assert.IsFalse(MapCompanySetup.OutOfReach, "an answer came");

            _reads.Dequeue()(new ClientSetupReadOutcome(ClientCallableFault.NetworkUnavailable, default));
            Assert.IsTrue(MapCompanySetup.OutOfReach);
            MapCompanySetup.SignOut();
            Assert.IsFalse(MapCompanySetup.OutOfReach);
        }

        [Test]
        public void MissingAuth_OrSignOut_StopsEverything()
        {
            MapCompanySetup.HandleAuth("uid-1", Ready);
            ReplyRead(Start(Company(true)));
            _reads.Dequeue()(new ClientSetupReadOutcome(ClientCallableFault.MissingAuth, default));
            Assert.AreEqual(CompanySetupStep.Idle, MapCompanySetup.Step);

            MapCompanySetup.HandleAuth("uid-1", Ready);
            var late = _reads.Dequeue();
            MapCompanySetup.HandleAuth("", Ready);
            late(ReadOk(Start(NoCompany)));
            Assert.AreEqual(CompanySetupStep.Idle, MapCompanySetup.Step, "a late answer for a signed-out user is dropped");
            Assert.IsFalse(MapCompanySetup.SubmitName("Ad Lojistik"));
            Assert.IsFalse(MapCompanySetup.Retry());
        }

        [Test]
        public void AnotherUser_StartsOver()
        {
            MapCompanySetup.HandleAuth("uid-1", Ready);
            ReplyRead(Start(NoCompany));
            MapCompanySetup.HandleAuth("uid-2", Ready);
            Assert.AreEqual(CompanySetupStep.ReadStart, MapCompanySetup.Step);
            Assert.AreEqual("getMyStart", _calls[1]);
        }
    }
}
