using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Offline earnings: only the server's amounts, one tap one command, the server decides after a lost answer, one card
    /// per return and never without staff.
    /// </summary>
    public sealed class OfflineEarningsTests
    {
        readonly List<IReadOnlyDictionary<string, object>> _sent = new List<IReadOnlyDictionary<string, object>>();
        readonly List<ClientOfflineReceipt> _paid = new List<ClientOfflineReceipt>();
        Action<object> _answer;
        Action<Exception> _fail;
        Action _releaseRead;
        bool _holdReads;
        bool _readFails;
        bool _manager;
        int _reads;
        int _staffReads;
        Dictionary<string, object> _state;
        ClientEnvironmentSettings _settings;

        [SetUp]
        public void SetUp()
        {
            FirebaseClient.ResetForTests();
            ClientConnectionAuthorization.ResetForTests();
            ClientJobsRuntime.ResetForTests();
            ClientConnectionAuthorization.ApproveForTests();
            _sent.Clear();
            _paid.Clear();
            _answer = null;
            _fail = null;
            _releaseRead = null;
            _holdReads = _readFails = _manager = false;
            _reads = _staffReads = 0;
            _state = State(3, 2, true, false);
            _settings = BindEmulator();
        }

        [TearDown]
        public void TearDown()
        {
            ClientJobsRuntime.ResetForTests();
            ClientConnectionAuthorization.ResetForTests();
            FirebaseClient.ResetForTests();
            UnityEngine.Object.DestroyImmediate(_settings);
        }

        void SignIn()
        {
            var session = new ClientStaffSession();
            session.SetInvokers((name, payload, ok, fail) =>
            {
                if (name == ClientStaffCallables.GetMyStaff)
                {
                    _staffReads++;
                    ok(Envelope(Map("staffReady", true, "totals", Map("offlineCapBonus", _manager))));
                    return;
                }

                Assert.AreEqual(ClientStaffCallables.GetMyOfflineEarnings, name);
                _reads++;
                void Reply()
                {
                    if (_readFails)
                        fail(new TimeoutException());
                    else
                        ok(Envelope(_state));
                }

                if (_holdReads)
                    _releaseRead = Reply;
                else
                    Reply();
            }, (name, request, ok, fail) =>
            {
                Assert.AreEqual(ClientStaffCallables.ClaimOfflineEarnings, name);
                _sent.Add(request);
                _answer = ok;
                _fail = fail;
            });
            OfflineEarnings.HandleAuth("uid-a", Ready(), session);
            OfflineEarnings.Collected += receipt => _paid.Add(receipt);
        }

        /// <summary>
        /// Played on the local server (2 Jan): the sign-in read runs before there is a company, and after the first delivery the map's
        /// "Next goal" card stayed away until the Facility was opened. Setup's end asks it again, as the other reads.
        /// </summary>
        [Test]
        public void AfterTheCompanyIsFounded_TheGoalCardKnowsTheStaff_WithoutTheFacility()
        {
            _state = Map("hasCompany", false, "economyReady", false, "offlineReady", false);
            SignIn();
            Assert.AreEqual(1, _reads);
            Assert.IsFalse(MapGoals.Read(false).StaffKnown, "no company yet");

            _state = State(0, 0, false, false);
            _state["staffHire"] = Map("priceMinor", "1500000", "requiredLevel", 2);
            MapCompanySetup.ResetForTests();
            MapCompanySetup.Refresh();

            Assert.AreEqual(2, _reads, "one read more, not one per screen");
            var facts = MapGoals.Read(false);
            Assert.IsTrue(facts.StaffKnown, "known on the map, the Facility was never opened");
            Assert.AreEqual("1500000", facts.StaffTerms.PriceMinor, "the server's price");
            Assert.IsFalse(OfflineEarnings.CardDue, "nothing was earned: no card");
        }

        [Test]
        public void AReturnWithEarnings_HasOneCard_WithTheServersValues()
        {
            SignIn();
            Assert.IsTrue(OfflineEarnings.CardDue);
            var now = OfflineEarnings.Current;
            Assert.AreEqual("250000", now.ClaimableMinor);
            Assert.AreEqual("400000", now.GrossMinor);
            Assert.AreEqual("150000", now.SalaryMinor);
            Assert.AreEqual(TimeSpan.FromHours(2), now.Away);
            Assert.AreEqual(TimeSpan.FromHours(4), now.Cap);
            Assert.AreEqual(0, _staffReads, "no manager question while the time is not up");

            OfflineEarnings.CardTaken();
            OfflineEarnings.Refresh();
            Assert.IsFalse(OfflineEarnings.CardDue, "said Later: not again on this return");
            Assert.IsTrue(OfflineEarnings.Claimable, "the Facility's button still collects");
        }

        [Test]
        public void AReadThatFailedAtTheStart_GoesAgain_AndTheReturnKeepsItsCard()
        {
            // A start with a moment of no network lost the card of that return: nothing asked again (27 Dec).
            _readFails = true;
            SignIn();
            Assert.AreEqual(1, _reads);
            Assert.IsTrue(OfflineEarnings.Failed);
            Assert.IsFalse(OfflineEarnings.CardDue);

            _readFails = false;
            MapReadRecovery.Now();
            Assert.AreEqual(2, _reads);
            Assert.IsFalse(OfflineEarnings.Failed);
            Assert.IsTrue(OfflineEarnings.CardDue);
            MapReadRecovery.Now();
            Assert.AreEqual(2, _reads, "answered: not asked again");

            OfflineEarnings.SignOut();
            Assert.IsFalse(OfflineEarnings.Failed);
        }

        [Test]
        public void ReadsThatKeepFailing_WaitLongerEachTime_AlsoWhenEarningsWereReadBefore()
        {
            var now = 100d;
            MapReadRecovery.ResetForTests();
            MapReadRecovery.Clock = () => now;
            try
            {
                SignIn();
                Assert.IsNotNull(OfflineEarnings.Current);
                _readFails = _holdReads = true;
                OfflineEarnings.Refresh();
                _releaseRead();
                MapReadRecovery.Tick();
                now += 10d;
                MapReadRecovery.Tick();
                Assert.AreEqual(3, _reads, "the first wait");
                MapReadRecovery.Tick();
                _releaseRead();
                MapReadRecovery.Tick();
                now += 10d;
                MapReadRecovery.Tick();
                Assert.AreEqual(3, _reads, "a try on its way is no answer: the second wait is twice as long");
                now += 10d;
                MapReadRecovery.Tick();
                Assert.AreEqual(4, _reads);
            }
            finally
            {
                MapReadRecovery.ResetForTests();
            }
        }

        [Test]
        public void WithoutStaff_OrNothingToCollect_OrNotReady_ThereIsNoCard()
        {
            _state = State(0, 2, false, false);
            Rate(_state)["salaryPerHour"] = "0";
            SignIn();
            Assert.IsFalse(OfflineEarnings.CardDue);
            Assert.IsFalse(OfflineEarnings.TryClaim());

            OfflineEarnings.SignOut();
            _state = State(3, 2, true, false);
            Rate(_state)["salaryPerHour"] = "0";
            SignIn();
            Assert.IsTrue(OfflineEarnings.Claimable, "frozen earnings of dismissed staff stay collectable");
            Assert.IsFalse(OfflineEarnings.CardDue, "but no card without staff");

            OfflineEarnings.SignOut();
            _state = Map("hasCompany", true, "economyReady", true, "offlineReady", false);
            SignIn();
            Assert.IsFalse(OfflineEarnings.CardDue);
            Assert.IsFalse(OfflineEarnings.Claimable);
            Assert.AreEqual(0, _sent.Count);
        }

        [TestCase(false, true)]
        [TestCase(true, false)]
        public void TimeUp_PointsToAManagerOnlyWhenThereIsNone(bool manager, bool points)
        {
            _manager = manager;
            _state = State(3, 9, true, true);
            SignIn();
            Assert.IsTrue(OfflineEarnings.Current.Capped);
            Assert.AreEqual(points, OfflineEarnings.ManagerWouldHelp);
        }

        [Test]
        public void OneTap_SendsOnlyTheClaimSeqOnce_AndShowsTheReceiptsAmount()
        {
            SignIn();
            Assert.IsTrue(OfflineEarnings.TryClaim());
            Assert.IsFalse(OfflineEarnings.TryClaim(), "second tap while it is on its way");
            Assert.AreEqual(1, _sent.Count);
            var payload = (IReadOnlyDictionary<string, object>)_sent[0]["payload"];
            Assert.AreEqual(1, payload.Count);
            Assert.AreEqual(3, payload["claimSeq"]);
            Assert.AreEqual(0, _paid.Count, "nothing is paid before the server says so");

            _state = State(4, 0, false, false);
            _answer(Envelope(Receipt(3, "251000")));
            Assert.AreEqual(1, _paid.Count);
            Assert.AreEqual("251000", _paid[0].AmountMinor, "the answer's amount, not the estimate");
            Assert.IsFalse(OfflineEarnings.Claimable);
            Assert.IsFalse(OfflineEarnings.CardDue);
            Assert.AreEqual(2, _reads);
            Assert.AreEqual(1, _sent.Count);
        }

        [Test]
        public void ALostAnswer_ThatWasPaid_ClosesWithoutASecondCommand()
        {
            SignIn();
            OfflineEarnings.TryClaim();
            _holdReads = true;
            _fail(new TimeoutException());
            Assert.IsTrue(OfflineEarnings.Busy, "the server is asked before anything can be tapped");
            Assert.IsFalse(OfflineEarnings.TryClaim());
            _state = State(4, 0, false, false);
            _holdReads = false;
            _releaseRead();
            Assert.IsFalse(OfflineEarnings.Busy);
            Assert.IsFalse(OfflineEarnings.Claimable);
            Assert.AreEqual(0, _paid.Count, "no amount is made up");
            Assert.AreEqual(1, _sent.Count);
        }

        [Test]
        public void ALostAnswer_ThatWasNotPaid_LetsTheNextTapCarryTheSameKey()
        {
            SignIn();
            OfflineEarnings.TryClaim();
            _fail(new TimeoutException());
            Assert.IsFalse(OfflineEarnings.Busy);
            Assert.AreEqual(OpsContent.ClaimLost, OfflineEarnings.MessageKey);
            Assert.AreEqual(1, _sent.Count, "never repeated on its own");

            Assert.IsTrue(OfflineEarnings.TryClaim());
            Assert.AreEqual(2, _sent.Count);
            Assert.AreEqual(_sent[0]["idempotencyKey"], _sent[1]["idempotencyKey"]);
            _state = State(4, 0, false, false);
            _answer(Envelope(Receipt(3, "250000")));
            Assert.AreEqual(1, _paid.Count);
        }

        [Test]
        public void ALostAnswerAndALostRead_KeepTheKey()
        {
            SignIn();
            OfflineEarnings.TryClaim();
            _readFails = true;
            _fail(new TimeoutException());
            Assert.IsFalse(OfflineEarnings.Busy);
            Assert.AreEqual(OpsContent.ClaimLost, OfflineEarnings.MessageKey);
            OfflineEarnings.TryClaim();
            Assert.AreEqual(_sent[0]["idempotencyKey"], _sent[1]["idempotencyKey"]);
        }

        [Test]
        public void Stale_ReadsAgain_AndCloses()
        {
            SignIn();
            OfflineEarnings.TryClaim();
            _state = State(4, 0, false, false);
            _fail(new ClientCommandException("OFFLINE_EARNINGS_STALE"));
            Assert.IsFalse(OfflineEarnings.Claimable);
            Assert.AreEqual(0, _paid.Count);
            Assert.AreEqual(1, _sent.Count);
        }

        [Test]
        public void NotReady_ReadsAgain_AndSaysSoWhileTheServerStillOffersIt()
        {
            SignIn();
            OfflineEarnings.TryClaim();
            _fail(new ClientCommandException("OFFLINE_EARNINGS_NOT_READY"));
            Assert.AreEqual(2, _reads);
            Assert.IsTrue(OfflineEarnings.Claimable);
            Assert.AreEqual(OpsContent.ErrorOfflineEarningsNotReady, OfflineEarnings.MessageKey);

            OfflineEarnings.TryClaim();
            _state = State(3, 0, false, false);
            _fail(new ClientCommandException("OFFLINE_EARNINGS_NOT_READY"));
            Assert.IsFalse(OfflineEarnings.Claimable);
        }

        [Test]
        public void LiveHold_LeavesTheEarningsAndLooksNothingUp()
        {
            SignIn();
            OfflineEarnings.TryClaim();
            _fail(new ClientCommandException("LIVE_HOLD"));
            Assert.AreEqual(1, _reads);
            Assert.IsTrue(OfflineEarnings.Claimable);
            Assert.AreEqual(OpsContent.ErrorLiveHold, OfflineEarnings.MessageKey);
        }

        [Test]
        public void SignOut_IgnoresALateAnswer()
        {
            SignIn();
            OfflineEarnings.TryClaim();
            OfflineEarnings.SignOut();
            _answer(Envelope(Receipt(3, "250000")));
            Assert.AreEqual(0, _paid.Count);
            Assert.IsNull(OfflineEarnings.Current);
        }

        [Test]
        public void Demo_IsPlayableToTheEnd_SendsNothing_AndEndsWithASession()
        {
            var before = long.Parse(MapDispatchDemo.BalanceMinor);
            OfflineEarnings.Collected += receipt => _paid.Add(receipt);
            OfflineEarnings.BeginDemo(true);
            Assert.IsTrue(OfflineEarnings.CardDue);
            Assert.IsTrue(OfflineEarnings.TryClaim());
            Assert.AreEqual(1, _paid.Count);
            Assert.AreEqual(before + 250000, long.Parse(MapDispatchDemo.BalanceMinor));
            Assert.IsFalse(OfflineEarnings.TryClaim(), "paid once");
            Assert.AreEqual(0, OfflineEarnings.Commands);

            OfflineEarnings.Paused();
            OfflineEarnings.Resumed();
            Assert.IsTrue(OfflineEarnings.CardDue);
            Assert.IsTrue(OfflineEarnings.Current.Capped);

            _state = State(0, 0, false, false);
            SignIn();
            Assert.IsFalse(OfflineEarnings.Demo);
            Assert.AreEqual(0, OfflineEarnings.DemoEarned);
            Assert.IsFalse(OfflineEarnings.Claimable, "no demo amount for a signed-in player");
        }

        static IDictionary<string, object> Rate(Dictionary<string, object> state)
        {
            return (Dictionary<string, object>)state["rate"];
        }

        internal static Dictionary<string, object> State(int seq, int hours, bool claimable, bool capped)
        {
            const long hour = 3600000L;
            return Map("hasCompany", true, "economyReady", true, "offlineReady", true, "claimSeq", seq,
                "awayMs", hours * hour, "capMs", 4 * hour, "creditedMs", Math.Min(hours, 4) * hour, "capped", capped,
                "estimate", Map("grossMinor", "400000", "salaryMinor", "150000", "pendingMinor", "0",
                    "claimableMinor", claimable ? "250000" : "0"),
                "rate", Map("loadsPerHour", 4, "feePerLoad", "50000", "grossPerHour", "200000", "salaryPerHour", "75000", "netPerHour", "125000"),
                "claimable", claimable, "minClaimWindowMs", 900000L, "staffReady", true,
                "adBoost", Map("status", "deferred"), "premiumCapBonus", "deferred", "currency", "LGC", "scale", 2);
        }

        static Dictionary<string, object> Receipt(int seq, string amount)
        {
            return Map("claimSeq", seq, "status", "claimed", "amount", amount, "currency", "LGC", "scale", 2, "balance", "9999999");
        }

        internal static Dictionary<string, object> Map(params object[] pairs)
        {
            var map = new Dictionary<string, object>();
            for (var i = 0; i < pairs.Length; i += 2)
                map[(string)pairs[i]] = pairs[i + 1];
            return map;
        }

        internal static Dictionary<string, object> Envelope(object result)
        {
            return Map("protocolVersion", 1, "serverTime", "2026-12-23T10:00:00.000Z", "result", result);
        }

        /// <summary>The approved local emulator's settings; without them the command gate holds everything.</summary>
        internal static ClientEnvironmentSettings BindEmulator()
        {
            var settings = UnityEngine.ScriptableObject.CreateInstance<ClientEnvironmentSettings>();
            settings.Configure(
                ClientBackendEnvironment.LocalEmulator, ClientProtocol.DemoProjectId, "local-app", "fake-api-key", "127.0.0.1",
                ClientLocalEmulatorSecurity.FirestorePort, ClientLocalEmulatorSecurity.AuthPort,
                ClientLocalEmulatorSecurity.FunctionsOrigin, ClientProtocol.FunctionsRegion);
            ClientJobsRuntime.BindForTests(Ready(), new ClientReadSession(), settings);
            return settings;
        }

        internal static ClientBackendStatus Ready()
        {
            return new ClientBackendStatus(
                ClientBackendEnvironment.LocalEmulator, ClientConnectionDecision.ConnectToEmulator, ClientBackendPhase.Ready, "");
        }
    }
}
