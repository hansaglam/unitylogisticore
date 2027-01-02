using System.Collections.Generic;
using LogistiCore.Backend;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner, 22 Dec, decision 2 (a), second round: the first-setup commands (createCompany, initializeCompanyEconomy,
    /// provisionCompanyStarterFleet, provisionCompanyStarterFacility, selectHeadquarters) go out only on the local emulator; owner, 23 Dec: so do the commands behind the game's own buttons
    /// (never deleteMyAccount). The
    /// allowance comes from the environment (validated LocalEmulator settings, a ready ConnectToEmulator connection),
    /// never from a build flag. In the live environment the launch switches decide, not this list; for every other command elsewhere LIVE_HOLD stays.
    /// </summary>
    public sealed class ClientEmulatorFirstRunCommandsPureTests
    {
        static readonly string[] FirstRun =
        {
            "createCompany", "initializeCompanyEconomy", "provisionCompanyStarterFleet", "provisionCompanyStarterFacility", "selectHeadquarters"
        };

        static readonly string[] Play =
        {
            "acceptContract", "startDelivery", "rerouteDelivery", "resolveRoadMoment", "claimDeliveryReward", "refreshMyAcquisitionOffers",
            "buyTruckWithDriver", "hireDriver", "unlockCity", "placeStructure", "cancelConstruction", "claimStructureCompletion",
            "resolveFacilityMoment", "hireStaff", "fireStaff", "claimOfflineEarnings", "claimLoginReward", "claimQuestReward",
            "claimStorePurchase", "beginAdReward", "claimAdReward", "renameCompany", "claimTeamGift"
        };

        internal static readonly string[] Allowed = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Concat(FirstRun, Play));

        /// <summary>Every other command the client knows, plus every other backend command by name.</summary>
        internal static IEnumerable<string> OtherCommands()
        {
            var names = new List<string>(ClientCallableCatalog.CommandNames);
            names.Add(ClientCityCallables.UnlockCity);
            names.AddRange(new[]
            {
                "generateCompanyContractOffers", "provisionCompanyStarterFacility", "placeStructure", "cancelConstruction",
                "claimStructureCompletion", "claimOfflineEarnings", "hireStaff", "fireStaff", "claimLoginReward",
                "claimQuestReward", "resolveFacilityMoment", "deleteMyAccount", "registerMyPushToken", "clearMyPushToken",
                "ensurePlayerIdentity", "buyVehicle", "hireDriver", "acquireTrailer", "openWarehouse", "upgradeWarehouse",
                "takeCompanyLoan", "repayCompanyLoan", "quoteCompanyLoan", "cancelCompanyLoanQuote", "acceptContract",
                "startDelivery", "claimDeliveryReward", "rerouteDelivery", "CreateCompany", "createCompany ", "", null
            });
            names.RemoveAll(name => System.Array.IndexOf(Allowed, name) >= 0);
            return names;
        }

        [Test]
        public void TheAllowanceNamesExactlyTheSetupAndButtonCommands()
        {
            CollectionAssert.AreEquivalent(FirstRun, ClientCommandAuthorization.EmulatorFirstRunCallables);
            CollectionAssert.AreEquivalent(Play, ClientCommandAuthorization.EmulatorPlayCallables);
            CollectionAssert.DoesNotContain(Allowed, "deleteMyAccount");
            CollectionAssert.AreEquivalent(new[]
            {
                ClientCallableCatalog.CreateCompany, ClientCallableCatalog.InitializeCompanyEconomy,
                ClientCallableCatalog.ProvisionCompanyStarterFleet, ClientFacilityCallables.ProvisionCompanyStarterFacility,
                ClientCityCallables.SelectHeadquarters
            }, FirstRun);
        }

        [Test]
        public void OnTheEmulator_OnlyTheListedCommandsGoOut()
        {
            foreach (var callable in Allowed)
            {
                Assert.IsTrue(ClientCommandAuthorization.AllowsEmulator(callable, true, true), callable);
                Assert.IsFalse(ClientCommandAuthorization.AllowsEmulator(callable, true, false), callable + ": no Firebase app");
                Assert.IsFalse(ClientCommandAuthorization.AllowsEmulator(callable, false, true), callable + ": not the emulator");
            }

            foreach (var callable in OtherCommands())
                Assert.IsFalse(ClientCommandAuthorization.AllowsEmulator(callable, true, true), callable ?? "null");
        }

        [Test]
        public void WithoutEmulatorSettings_EveryCommandIsHeld()
        {
            var statuses = new[]
            {
                new ClientBackendStatus(ClientBackendEnvironment.Production, ClientConnectionDecision.ConnectToProduction, ClientBackendPhase.Ready, ""),
                new ClientBackendStatus(ClientBackendEnvironment.LocalEmulator, ClientConnectionDecision.ConnectToEmulator, ClientBackendPhase.Ready, ""),
                new ClientBackendStatus(ClientBackendEnvironment.Development, ClientConnectionDecision.Refused, ClientBackendPhase.Offline, ""),
                default(ClientBackendStatus)
            };
            foreach (var status in statuses)
            {
                foreach (var callable in Allowed)
                    Assert.IsFalse(ClientCommandAuthorization.AllowsDispatch(callable, null, status, true), callable + " " + status.Environment);
                foreach (var callable in OtherCommands())
                    Assert.IsFalse(ClientCommandAuthorization.AllowsDispatch(callable, null, status, true), callable + " " + status.Environment);
            }
        }
    }

    /// <summary>The same decision with real settings (engine: ScriptableObject).</summary>
    public sealed class ClientEmulatorFirstRunCommandsTests
    {
        static readonly ClientBackendStatus EmulatorReady = new ClientBackendStatus(
            ClientBackendEnvironment.LocalEmulator, ClientConnectionDecision.ConnectToEmulator, ClientBackendPhase.Ready, "");

        static readonly ClientBackendStatus ProductionReady = new ClientBackendStatus(
            ClientBackendEnvironment.Production, ClientConnectionDecision.ConnectToProduction, ClientBackendPhase.Ready, "");

        readonly List<ClientEnvironmentSettings> _made = new List<ClientEnvironmentSettings>();

        [TearDown]
        public void TearDown()
        {
            foreach (var settings in _made)
                Object.DestroyImmediate(settings);
            _made.Clear();
        }

        ClientEnvironmentSettings Local(string host = "127.0.0.1", string project = ClientProtocol.DemoProjectId)
        {
            var settings = ScriptableObject.CreateInstance<ClientEnvironmentSettings>();
            settings.Configure(
                ClientBackendEnvironment.LocalEmulator,
                project,
                "local-app",
                "fake-api-key",
                host,
                ClientLocalEmulatorSecurity.FirestorePort,
                ClientLocalEmulatorSecurity.AuthPort,
                ClientLocalEmulatorSecurity.FunctionsOrigin,
                ClientProtocol.FunctionsRegion);
            _made.Add(settings);
            return settings;
        }

        ClientEnvironmentSettings Production()
        {
            var settings = ScriptableObject.CreateInstance<ClientEnvironmentSettings>();
            settings.Configure(ClientBackendEnvironment.Production);
            settings.ConfigureProduction(
                "launch-project-under-test",
                "1:000:ios:under-test",
                "ios-key-under-test",
                "1:000:android:under-test",
                "android-key-under-test");
            _made.Add(settings);
            return settings;
        }

        [Test]
        public void LocalEmulator_SendsOnlyTheListedCommands()
        {
            var settings = Local();
            foreach (var callable in ClientEmulatorFirstRunCommandsPureTests.Allowed)
                Assert.IsTrue(ClientCommandAuthorization.AllowsDispatch(callable, settings, EmulatorReady, true), callable);
            foreach (var callable in ClientEmulatorFirstRunCommandsPureTests.OtherCommands())
                Assert.IsFalse(ClientCommandAuthorization.AllowsDispatch(callable, settings, EmulatorReady, true), callable ?? "null");
            Assert.IsFalse(ClientCommandAuthorization.AllowsDispatch(settings, EmulatorReady, true), "the callable-free gate is unchanged");
        }

        [Test]
        public void Live_CommandsNeedAReadyProductionConnectionNotTheEmulatorList()
        {
            var settings = Production();
            // Since 30 Dec 2026 the live switches are on: with Production settings and a ready connection every command goes
            // out, the listed ones and the rest alike (deleteMyAccount too); what live offers is the server's list.
            foreach (var callable in ClientEmulatorFirstRunCommandsPureTests.Allowed)
                Assert.IsTrue(ClientCommandAuthorization.AllowsDispatch(callable, settings, ProductionReady, true), callable);
            Assert.IsTrue(ClientCommandAuthorization.AllowsDispatch("deleteMyAccount", settings, ProductionReady, true));
            foreach (var callable in ClientEmulatorFirstRunCommandsPureTests.Allowed)
                Assert.IsFalse(ClientCommandAuthorization.AllowsDispatch(callable, settings, ProductionReady, false), callable + ": no Firebase app");

            // Production settings with an emulator-looking status: held (the settings are not the emulator).
            foreach (var callable in ClientEmulatorFirstRunCommandsPureTests.Allowed)
                Assert.IsFalse(ClientCommandAuthorization.AllowsDispatch(callable, settings, EmulatorReady, true), callable);
        }

        [Test]
        public void NonEmulatorConnections_KeepTheListedCommandsHeld()
        {
            var cases = new[]
            {
                (Local("10.0.0.5"), EmulatorReady, "non-loopback host"),
                (Local(project: "logisticore-live-under-test"), EmulatorReady, "not the demo project"),
                (Local(), ProductionReady, "a Production connection"),
                (Local(), new ClientBackendStatus(ClientBackendEnvironment.LocalEmulator, ClientConnectionDecision.ConnectToEmulator, ClientBackendPhase.Starting, ""), "not ready"),
                (Local(), new ClientBackendStatus(ClientBackendEnvironment.LocalEmulator, ClientConnectionDecision.Refused, ClientBackendPhase.Offline, ""), "refused")
            };
            foreach (var (settings, status, what) in cases)
            {
                foreach (var callable in ClientEmulatorFirstRunCommandsPureTests.Allowed)
                    Assert.IsFalse(ClientCommandAuthorization.AllowsDispatch(callable, settings, status, true), callable + ": " + what);
            }

            foreach (var callable in ClientEmulatorFirstRunCommandsPureTests.Allowed)
                Assert.IsFalse(ClientCommandAuthorization.AllowsDispatch(callable, Local(), EmulatorReady, false), callable + ": no Firebase app");
        }
    }
}
