using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;

namespace LogistiCore.Tests
{
    /// <summary>The knock that wakes the live server while the opening film plays: live only, once, and never a command.</summary>
    public sealed class ServerWakeTests
    {
        const string Project = "made-up-project";
        readonly List<string> _knocks = new List<string>();

        [SetUp]
        public void SetUp()
        {
            ServerWake.ResetForTests();
            _knocks.Clear();
            ServerWake.Knock = _knocks.Add;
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
        public void ANewPlayer_WakesEverythingFirstSetupNeeds_Once()
        {
            var sent = ServerWake.Wake(Live(), Project, true);
            Assert.AreEqual(sent, _knocks.Count);
            CollectionAssert.AllItemsAreUnique(_knocks);
            foreach (var step in (CompanySetupStep[])Enum.GetValues(typeof(CompanySetupStep)))
            {
                var name = MapCompanySetupPlan.Callable(step);
                if (name.Length > 0)
                    CollectionAssert.Contains(_knocks, ServerWake.Address(Project, name), step + " is awake");
            }

            CollectionAssert.Contains(_knocks, ServerWake.Address(Project, ClientCityCallables.SelectHeadquarters));
            Assert.AreEqual(0, ServerWake.Wake(Live(), Project, true), "once per start");
            Assert.AreEqual(sent, _knocks.Count);
        }

        [Test]
        public void AReturningPlayer_WakesOnlySetupsReads()
        {
            ServerWake.Wake(Live(), Project, false);
            Assert.AreEqual(4, _knocks.Count);
            CollectionAssert.DoesNotContain(_knocks, ServerWake.Address(Project, ClientSetupCallables.CreateCompany));
        }

        [Test]
        public void OnlyTheLiveServer_IsWoken()
        {
            Assert.AreEqual(0, ServerWake.Wake(Status(ClientBackendEnvironment.LocalEmulator, ClientConnectionDecision.ConnectToEmulator, ClientBackendPhase.Ready), Project, true));
            Assert.AreEqual(0, ServerWake.Wake(Status(ClientBackendEnvironment.Unconfigured, ClientConnectionDecision.StayOffline, ClientBackendPhase.Offline), Project, true));
            Assert.AreEqual(0, ServerWake.Wake(Status(ClientBackendEnvironment.Production, ClientConnectionDecision.Refused, ClientBackendPhase.Refused), Project, true));
            Assert.AreEqual(0, ServerWake.Wake(Live(ClientBackendPhase.Starting), Project, true), "not before Firebase is ready");
            Assert.AreEqual(0, ServerWake.Wake(Live(), "", true), "no project, no address");
            Assert.IsEmpty(_knocks);
        }

        [Test]
        public void TheAddress_IsTheOneTheSdkCalls()
        {
            Assert.AreEqual("https://us-central1-made-up-project.cloudfunctions.net/getMyCompanyState", ServerWake.Address(Project, "getMyCompanyState"));
        }
    }
}
