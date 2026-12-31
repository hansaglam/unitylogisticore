using LogistiCore.Backend;
using LogistiCore.UI;
using NUnit.Framework;

namespace LogistiCore.Tests
{
    /// <summary>The knock that wakes the live server while the opening film plays: live only and once.</summary>
    public sealed class ServerWakeTests
    {
        int _knocks;

        [SetUp]
        public void SetUp()
        {
            ServerWake.ResetForTests();
            _knocks = 0;
            ServerWake.Knock = () => _knocks++;
        }

        [TearDown]
        public void TearDown() => ServerWake.ResetForTests();

        static ClientBackendStatus Status(ClientBackendEnvironment environment, ClientConnectionDecision decision, ClientBackendPhase phase)
        {
            return new ClientBackendStatus(environment, decision, phase, "");
        }

        static ClientBackendStatus Live(ClientBackendPhase phase = ClientBackendPhase.Ready)
        {
            return Status(ClientBackendEnvironment.Production, ClientConnectionDecision.ConnectToProduction, phase);
        }

        [Test]
        public void TheLiveServer_IsWokenOncePerStart()
        {
            Assert.IsTrue(ServerWake.Wake(Live()));
            Assert.IsFalse(ServerWake.Wake(Live()), "once per start");
            Assert.AreEqual(1, _knocks);
        }

        [Test]
        public void NoOtherServer_IsWoken_AndTheLiveOneNotBeforeFirebaseIsReady()
        {
            Assert.IsFalse(ServerWake.Wake(Status(ClientBackendEnvironment.LocalEmulator, ClientConnectionDecision.ConnectToEmulator, ClientBackendPhase.Ready)));
            Assert.IsFalse(ServerWake.Wake(Status(ClientBackendEnvironment.Unconfigured, ClientConnectionDecision.StayOffline, ClientBackendPhase.Offline)));
            Assert.IsFalse(ServerWake.Wake(Status(ClientBackendEnvironment.Production, ClientConnectionDecision.Refused, ClientBackendPhase.Refused)));
            Assert.IsFalse(ServerWake.Wake(Live(ClientBackendPhase.Starting)));
            Assert.AreEqual(0, _knocks);
            Assert.IsTrue(ServerWake.Wake(Live()), "a refused look does not use up the one knock");
        }
    }
}
