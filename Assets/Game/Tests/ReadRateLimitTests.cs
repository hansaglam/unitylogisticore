using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using NUnit.Framework;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Day 9 addendum: the backend's per-UID read limit (READ_RATE_LIMITED, resource-exhausted). A refused
    /// read becomes <see cref="ClientCallableFault.RateLimited"/>, is never retried by the session or the
    /// store (one invoke), and the screen shows errors.read_rate_limited instead of its generic error.
    /// </summary>
    public sealed class ReadRateLimitTests
    {
        [SetUp]
        public void SetUp()
        {
            FirebaseClient.ResetForTests();
            ClientConnectionAuthorization.ResetForTests();
            ClientJobsRuntime.ResetForTests();
            MapJobsContractsRead.ResetForTests();
            MapJobsStore.ClearTrusted();
        }

        [TearDown]
        public void TearDown()
        {
            SetUp();
        }

        [Test]
        public void Fault_IsRateLimitedAndNeverRetryable()
        {
            Assert.AreEqual(ClientCallableFault.RateLimited, ClientCallableErrors.FromDetailsCode("READ_RATE_LIMITED"));
            Assert.IsFalse(ClientCallableErrors.MayRetryRead(ClientCallableFault.RateLimited));
            Assert.IsFalse(ClientCallableErrors.MayRetryCommand(ClientCallableFault.RateLimited));
            Assert.IsTrue(ClientCallableErrors.IsReadRateLimited(new ClientCommandException("READ_RATE_LIMITED")));
            Assert.IsTrue(ClientCallableErrors.IsReadRateLimited(new AggregateException(new ClientCommandException("READ_RATE_LIMITED"))));
            Assert.IsFalse(ClientCallableErrors.IsReadRateLimited(new ClientCommandException("LIVE_HOLD")));
            Assert.IsFalse(ClientCallableErrors.IsReadRateLimited(new TimeoutException()));
            Assert.AreEqual("errors.read_rate_limited", ClientCallableErrors.MessageKey("READ_RATE_LIMITED"));
            Assert.AreEqual(OpsContent.ErrorReadRateLimited, OpsContent.ReadErrorKey(true, OpsContent.JobsError));
            Assert.AreEqual(OpsContent.JobsError, OpsContent.ReadErrorKey(false, OpsContent.JobsError));
        }

        [Test]
        public void ReadSession_ReportsRateLimitedAfterOneInvoke()
        {
            ClientConnectionAuthorization.ApproveForTests();
            var read = new ClientReadSession();
            read.SetInvoker((name, payload) => throw new ClientCommandException("READ_RATE_LIMITED"));
            var outcome = read.Read(ClientCallableCatalog.GetMyContracts, ReadyStatus(), true, ClientValue.ReadRequest());
            Assert.AreEqual(ClientCallableFault.RateLimited, outcome.Fault);
            Assert.AreEqual(1, read.InvokeCount, "no retry");
        }

        [Test]
        public void DailySession_ReportsRateLimitedAfterOneInvoke()
        {
            ClientConnectionAuthorization.ApproveForTests();
            var reads = 0;
            var session = new ClientDailySession();
            session.SetInvokers((name, payload, completed, failed) =>
            {
                reads++;
                failed(new ClientCommandException("READ_RATE_LIMITED"));
            }, null);
            ClientDailyReadOutcome outcome = default;
            session.ReadAsync(ReadyStatus(), true, o => outcome = o);
            Assert.AreEqual(ClientCallableFault.RateLimited, outcome.Fault);
            Assert.AreEqual(1, reads, "no retry");
        }

        [Test]
        public void JobsStore_ShowsTheRateLimitLineAndDoesNotLoop()
        {
            ClientConnectionAuthorization.ApproveForTests();
            var invokes = 0;
            var read = new ClientReadSession();
            read.SetInvoker((name, payload) =>
            {
                invokes++;
                throw new ClientCommandException("READ_RATE_LIMITED");
            });

            MapJobsContractsRead.HandleAuth("uid-a", ReadyStatus(), read);
            Assert.AreEqual(1, invokes, "one read, no retry loop");
            Assert.IsTrue(MapJobsContractsRead.RateLimited);
            Assert.AreEqual(MapJobsStatus.Error, MapJobsStore.Current.Status);
            Assert.AreEqual(
                OpsContent.ErrorReadRateLimited,
                OpsContent.ReadErrorKey(MapJobsContractsRead.RateLimited, OpsContent.JobsError));

            // Only the next normal refresh (here: the player opening the panel) reads again.
            MapJobsContractsRead.TryRefresh();
            Assert.AreEqual(2, invokes);
            MapJobsContractsRead.SignOut();
            Assert.IsFalse(MapJobsContractsRead.RateLimited);
        }

        static ClientBackendStatus ReadyStatus()
        {
            return new ClientBackendStatus(
                ClientBackendEnvironment.LocalEmulator,
                ClientConnectionDecision.ConnectToEmulator,
                ClientBackendPhase.Ready,
                "");
        }
    }
}
