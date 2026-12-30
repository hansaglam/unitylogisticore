using LogistiCore.Backend;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// İ9 read gate (owner's decision (a), 21 Dec): live reads in Production open with the same two committed launch
    /// switches as live commands, through one shared predicate (<see cref="ClientLiveLaunchGate"/>). Both switches are
    /// off, so every Production read is refused exactly as before; the local emulator read gate is unchanged.
    /// </summary>
    public class ClientLiveReadGateTests
    {
        static readonly ClientBackendEnvironment[] Environments =
        {
            ClientBackendEnvironment.Unconfigured,
            ClientBackendEnvironment.LocalEmulator,
            ClientBackendEnvironment.Development,
            ClientBackendEnvironment.Production
        };

        static readonly ClientConnectionDecision[] Decisions =
        {
            ClientConnectionDecision.StayOffline,
            ClientConnectionDecision.Refused,
            ClientConnectionDecision.ConnectToEmulator,
            ClientConnectionDecision.ConnectToDevelopment,
            ClientConnectionDecision.ConnectToProduction
        };

        static readonly ClientBackendPhase[] Phases =
        {
            ClientBackendPhase.Idle,
            ClientBackendPhase.Offline,
            ClientBackendPhase.Refused,
            ClientBackendPhase.Starting,
            ClientBackendPhase.Ready,
            ClientBackendPhase.Failed
        };

        static readonly bool[] Flags = { false, true };

        [TearDown]
        public void TearDown()
        {
            ClientJobsRuntime.ResetForTests();
        }

        [Test]
        public void LiveReads_EveryCombination_ProductionNeedsBothSwitchesEmulatorGateUnchanged()
        {
            var productionOpened = 0;
            foreach (var settingsEnvironment in Environments)
            foreach (var profile in Flags)
            foreach (var emulatorReads in Flags)
            foreach (var statusEnvironment in Environments)
            foreach (var decision in Decisions)
            foreach (var phase in Phases)
            foreach (var productionApproved in Flags)
            foreach (var liveCommands in Flags)
            {
                var status = new ClientBackendStatus(statusEnvironment, decision, phase, "");
                var production = productionApproved
                    && liveCommands
                    && profile
                    && settingsEnvironment == ClientBackendEnvironment.Production
                    && statusEnvironment == ClientBackendEnvironment.Production
                    && decision == ClientConnectionDecision.ConnectToProduction
                    && phase == ClientBackendPhase.Ready;
                var actual = ClientReadAuthorization.AllowsLiveReads(
                    settingsEnvironment, profile, emulatorReads, status, productionApproved, liveCommands);
                Assert.AreEqual(production || emulatorReads, actual,
                    settingsEnvironment + " profile=" + profile + " emulator=" + emulatorReads + " " + statusEnvironment
                    + " " + decision + " " + phase + " approved=" + productionApproved + " live=" + liveCommands);
                if (production && !emulatorReads)
                    productionOpened++;
            }

            Assert.AreEqual(1, productionOpened);
        }

        [Test]
        public void LiveReads_WithTheCommittedSwitches_OpenOnlyForReadyProductionWithProfile()
        {
            var opened = 0;
            foreach (var settingsEnvironment in Environments)
            foreach (var profile in Flags)
            foreach (var decision in Decisions)
            foreach (var phase in Phases)
            {
                var status = new ClientBackendStatus(ClientBackendEnvironment.Production, decision, phase, "");
                var expected = profile
                    && settingsEnvironment == ClientBackendEnvironment.Production
                    && decision == ClientConnectionDecision.ConnectToProduction
                    && phase == ClientBackendPhase.Ready;
                Assert.AreEqual(expected, ClientReadAuthorization.AllowsLiveReads(
                        settingsEnvironment,
                        profile,
                        false,
                        status,
                        ClientLaunchSwitches.ProductionApproved,
                        ClientLaunchSwitches.LiveCommands),
                    settingsEnvironment + " profile=" + profile + " " + decision + " " + phase);
                if (expected)
                    opened++;
            }

            Assert.AreEqual(1, opened);
        }

        [Test]
        public void LiveReads_OneSwitchAloneNeverOpensProduction()
        {
            var ready = ProductionReady();
            Assert.IsFalse(ClientReadAuthorization.AllowsLiveReads(
                ClientBackendEnvironment.Production, true, false, ready, true, false));
            Assert.IsFalse(ClientReadAuthorization.AllowsLiveReads(
                ClientBackendEnvironment.Production, true, false, ready, false, true));
            Assert.IsTrue(ClientReadAuthorization.AllowsLiveReads(
                ClientBackendEnvironment.Production, true, false, ready, true, true));
        }

        [Test]
        public void ReadsAndCommands_ShareOneProductionPredicate()
        {
            var opened = 0;
            foreach (var settingsEnvironment in Environments)
            foreach (var profile in Flags)
            foreach (var statusEnvironment in Environments)
            foreach (var decision in Decisions)
            foreach (var phase in Phases)
            foreach (var productionApproved in Flags)
            foreach (var liveCommands in Flags)
            {
                var status = new ClientBackendStatus(statusEnvironment, decision, phase, "");
                var gate = ClientLiveLaunchGate.Opens(settingsEnvironment, profile, status, productionApproved, liveCommands);
                var read = ClientReadAuthorization.AllowsLiveReads(
                    settingsEnvironment, profile, false, status, productionApproved, liveCommands);
                var command = ClientCommandAuthorization.AllowsLiveFunctions(
                    settingsEnvironment, profile, status, productionApproved, liveCommands);
                var label = settingsEnvironment + " profile=" + profile + " " + statusEnvironment + " " + decision + " "
                    + phase + " approved=" + productionApproved + " live=" + liveCommands;
                Assert.AreEqual(gate, read, "read " + label);
                Assert.AreEqual(gate, command, "command " + label);
                if (gate)
                    opened++;
            }

            Assert.AreEqual(1, opened);
        }

        [Test]
        public void WithoutSettings_NoReadIsAllowed()
        {
            Assert.IsFalse(ClientReadAuthorization.AllowsLiveReads(null, ProductionReady()));
            Assert.IsFalse(ClientReadAuthorization.AllowsLiveReads(null, ProductionReady(), true, true));
            Assert.IsFalse(ClientReadAuthorization.AllowsLiveReads(null, EmulatorReady()));
            Assert.IsFalse(ClientLiveLaunchGate.Opens(null, ProductionReady(), true, true));
        }

        [Test]
        public void CompleteProductionSettings_ReadsAndCommandsOpenTogetherOnlyWithBothSwitches()
        {
            var settings = CompleteProduction();
            try
            {
                var ready = ProductionReady();
                Assert.IsTrue(ClientReadAuthorization.AllowsLiveReads(settings, ready), "the committed switches");
                Assert.IsTrue(ClientCommandAuthorization.AllowsLiveFunctions(settings, ready));
                Assert.IsTrue(ClientLiveLaunchGate.Opens(settings, ready));
                foreach (var productionApproved in Flags)
                foreach (var liveCommands in Flags)
                {
                    var expected = productionApproved && liveCommands;
                    Assert.AreEqual(expected, ClientReadAuthorization.AllowsLiveReads(
                        settings, ready, productionApproved, liveCommands));
                    Assert.AreEqual(expected, ClientLiveLaunchGate.Opens(settings, ready, productionApproved, liveCommands));
                }

                ClientJobsRuntime.BindForTests(ready, new ClientReadSession(), settings);
                Assert.IsTrue(ClientReadAuthorization.IsApproved(ready));
                Assert.IsTrue(ClientJobsRuntime.LiveAttached);
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void LocalEmulatorSettings_ReadGateIsTheUnchangedEmulatorGate()
        {
            var settings = ValidLocal();
            try
            {
                foreach (var statusEnvironment in Environments)
                foreach (var decision in Decisions)
                foreach (var phase in Phases)
                foreach (var productionApproved in Flags)
                foreach (var liveCommands in Flags)
                {
                    var status = new ClientBackendStatus(statusEnvironment, decision, phase, "");
                    Assert.AreEqual(
                        ClientLocalEmulatorSecurity.AllowsLiveReads(settings, status),
                        ClientReadAuthorization.AllowsLiveReads(settings, status, productionApproved, liveCommands),
                        statusEnvironment + " " + decision + " " + phase);
                }

                Assert.IsTrue(ClientReadAuthorization.AllowsLiveReads(settings, EmulatorReady()));
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        static ClientBackendStatus ProductionReady()
        {
            return new ClientBackendStatus(
                ClientBackendEnvironment.Production,
                ClientConnectionDecision.ConnectToProduction,
                ClientBackendPhase.Ready,
                "");
        }

        static ClientBackendStatus EmulatorReady()
        {
            return new ClientBackendStatus(
                ClientBackendEnvironment.LocalEmulator,
                ClientConnectionDecision.ConnectToEmulator,
                ClientBackendPhase.Ready,
                "");
        }

        static ClientEnvironmentSettings CompleteProduction()
        {
            var settings = ScriptableObject.CreateInstance<ClientEnvironmentSettings>();
            settings.Configure(ClientBackendEnvironment.Production);
            settings.ConfigureProduction(
                "launch-project-under-test",
                "1:000:ios:under-test",
                "ios-key-under-test",
                "1:000:android:under-test",
                "android-key-under-test");
            return settings;
        }

        static ClientEnvironmentSettings ValidLocal()
        {
            var settings = ScriptableObject.CreateInstance<ClientEnvironmentSettings>();
            settings.Configure(
                ClientBackendEnvironment.LocalEmulator,
                ClientProtocol.DemoProjectId,
                "local-app",
                "fake-api-key",
                "127.0.0.1",
                ClientLocalEmulatorSecurity.FirestorePort,
                ClientLocalEmulatorSecurity.AuthPort,
                ClientLocalEmulatorSecurity.FunctionsOrigin,
                ClientProtocol.FunctionsRegion);
            return settings;
        }
    }
}
