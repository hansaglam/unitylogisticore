using System;
using LogistiCore.Backend;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// İ9: LIVE_HOLD by environment. Live commands open only in Production with a complete profile, a ready
    /// ConnectToProduction connection and the committed LiveCommands switch on (since the owner's word of 30 Dec 2026).
    /// </summary>
    public class ClientLiveHoldSwitchTests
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

        [TearDown]
        public void TearDown()
        {
            ClientJobsRuntime.ResetForTests();
        }

        [Test]
        public void LiveSwitches_AreOnSinceTheOwnersWord_SalesAdsAndCrashReportsAreNot()
        {
            Assert.IsTrue(ClientLaunchSwitches.LiveCommands);
            Assert.IsTrue(ClientLaunchSwitches.ProductionApproved);
            Assert.IsFalse(ClientLaunchSwitches.StorePurchases);
            Assert.IsFalse(ClientLaunchSwitches.RewardedAds);
            Assert.IsFalse(ClientLaunchSwitches.CrashReports);
        }

        [Test]
        public void LiveFunctions_OpenOnlyForReadyProductionWithProfileAndSwitch()
        {
            var opened = 0;
            foreach (var settingsEnvironment in Environments)
            foreach (var profile in new[] { false, true })
            foreach (var statusEnvironment in Environments)
            foreach (var decision in Decisions)
            foreach (var phase in Phases)
            foreach (var liveCommands in new[] { false, true })
            {
                var status = new ClientBackendStatus(statusEnvironment, decision, phase, "");
                var expected = liveCommands
                    && profile
                    && settingsEnvironment == ClientBackendEnvironment.Production
                    && statusEnvironment == ClientBackendEnvironment.Production
                    && decision == ClientConnectionDecision.ConnectToProduction
                    && phase == ClientBackendPhase.Ready;
                var actual = ClientCommandAuthorization.AllowsLiveFunctions(settingsEnvironment, profile, status, liveCommands);
                Assert.AreEqual(expected, actual,
                    settingsEnvironment + " profile=" + profile + " " + statusEnvironment + " " + decision + " " + phase
                    + " switch=" + liveCommands);
                if (actual)
                    opened++;
            }

            Assert.AreEqual(1, opened);
        }

        [Test]
        public void SwitchOff_KeepsEveryCombinationClosed()
        {
            foreach (var settingsEnvironment in Environments)
            foreach (var profile in new[] { false, true })
            foreach (var statusEnvironment in Environments)
            foreach (var decision in Decisions)
            foreach (var phase in Phases)
            {
                var status = new ClientBackendStatus(statusEnvironment, decision, phase, "");
                Assert.IsFalse(ClientCommandAuthorization.AllowsLiveFunctions(
                    settingsEnvironment, profile, status, false));
            }
        }

        [Test]
        public void LocalEmulator_StaysOnLiveHoldEvenWithTheSwitchOn()
        {
            var ready = new ClientBackendStatus(
                ClientBackendEnvironment.LocalEmulator,
                ClientConnectionDecision.ConnectToEmulator,
                ClientBackendPhase.Ready,
                "");
            Assert.IsFalse(ClientCommandAuthorization.AllowsLiveFunctions(
                ClientBackendEnvironment.LocalEmulator, true, ready, true));
            Assert.IsFalse(ClientCommandAuthorization.AllowsLiveFunctions(
                ClientBackendEnvironment.LocalEmulator, false, ready, true));
        }

        [Test]
        public void WithoutSettings_NothingIsAllowed()
        {
            var ready = ProductionReady();
            Assert.IsFalse(ClientCommandAuthorization.AllowsLiveFunctions(null, ready));
            Assert.IsFalse(ClientCommandAuthorization.AllowsDispatch(null, ready, true));
            Assert.IsFalse(ClientCommandAuthorization.AllowsLiveFunctions(null, default(ClientBackendStatus)));
        }

        [Test]
        public void CompleteProductionSettings_SendCommandsOnlyWithAReadyConnectionAndFirebase()
        {
            var settings = CompleteProduction();
            try
            {
                Assert.IsTrue(ClientCommandAuthorization.AllowsLiveFunctions(settings, ProductionReady()));
                Assert.IsTrue(ClientCommandAuthorization.AllowsDispatch(settings, ProductionReady(), true));
                Assert.IsFalse(ClientCommandAuthorization.AllowsDispatch(settings, ProductionReady(), false), "no Firebase app");
                Assert.IsFalse(ClientCommandAuthorization.AllowsDispatch(settings, ProductionStarting(), true), "not ready");
                Assert.IsFalse(ClientCommandAuthorization.AllowsLiveFunctions(
                    settings.Environment, settings.Production.IsComplete, ProductionReady(), false));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void CommandSessionGate_OpensProductionOnlyWhenReady()
        {
            var settings = CompleteProduction();
            try
            {
                ClientJobsRuntime.BindForTests(ProductionReady(), new ClientReadSession(), settings);
                Assert.IsTrue(ClientCommandAuthorization.IsApproved(ProductionReady()));
                Assert.IsTrue(ClientReadAuthorization.IsApproved(ProductionReady()));
                Assert.IsFalse(ClientCommandAuthorization.IsApproved(ProductionStarting()));
                Assert.IsFalse(ClientReadAuthorization.IsApproved(ProductionStarting()));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void CommandInvoker_WithProductionSettingsButNoFirebase_FailsWithLiveHold()
        {
            var settings = CompleteProduction();
            try
            {
                ClientJobsRuntime.BindForTests(ProductionReady(), new ClientReadSession(), settings);
                ClientFunctionsCommandInvoker.ResetForTests();
                Exception failure = null;
                ClientFunctionsCommandInvoker.Invoke(
                    ClientCallableCatalog.AcceptContract,
                    ClientValue.CommandRequest(
                        "accept_offered_contract_key",
                        ClientValue.AcceptContractPayload("offer_ankara_bursa")),
                    _ => Assert.Fail("live command"),
                    error => failure = error);

                Assert.IsInstanceOf<ClientCommandException>(failure);
                Assert.AreEqual("LIVE_HOLD", ((ClientCommandException)failure).DetailsCode);
                Assert.AreEqual(0, ClientFunctionsCommandInvoker.CallAsyncAttempts);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(settings);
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

        static ClientBackendStatus ProductionStarting()
        {
            return new ClientBackendStatus(
                ClientBackendEnvironment.Production,
                ClientConnectionDecision.ConnectToProduction,
                ClientBackendPhase.Starting,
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
    }
}
