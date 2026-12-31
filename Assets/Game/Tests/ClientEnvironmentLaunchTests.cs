using System;
using System.IO;
using System.Linq;
using LogistiCore.Backend;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// İ9: one explicit environment setting with an empty Production profile; Production stays refused while the
    /// ProductionApproved switch is off (the owner opened it on 30 Dec 2026) or the profile is incomplete.
    /// </summary>
    public class ClientEnvironmentLaunchTests
    {
        const string SharedAssetFile = "Assets/Game/Backend/Resources/ClientEnvironment.asset";
        const string LiveProject = "launch-project-under-test";
        const string IosApp = "1:000:ios:under-test";
        const string IosKey = "ios-key-under-test";
        const string AndroidApp = "1:000:android:under-test";
        const string AndroidKey = "android-key-under-test";

        [Test]
        public void ProductionApprovedSwitch_IsOnSinceTheOwnersWord()
        {
            Assert.IsTrue(ClientLaunchSwitches.ProductionApproved);
        }

        [Test]
        public void CommittedAsset_IsUnconfiguredWithEveryValueEmpty()
        {
            var lines = File.ReadAllLines(SharedAssetFile);
            var fields = new[]
            {
                "environment", "projectId", "appId", "apiKey", "emulatorHost", "emulatorFirestorePort",
                "emulatorAuthPort", "functionsEmulatorOrigin", "functionsRegion", "messagingSenderId", "production",
                "iosAppId", "iosApiKey", "androidAppId", "androidApiKey"
            };

            foreach (var field in fields)
                Assert.IsTrue(lines.Any(line => line.TrimStart().StartsWith(field + ":", StringComparison.Ordinal)), field);

            var started = false;
            foreach (var line in lines)
            {
                var trimmed = line.Trim();
                if (trimmed.StartsWith("m_EditorClassIdentifier:", StringComparison.Ordinal))
                {
                    started = true;
                    continue;
                }

                if (!started)
                    continue;
                var colon = trimmed.IndexOf(':');
                Assert.Greater(colon, 0, line);
                var name = trimmed.Substring(0, colon);
                var value = trimmed.Substring(colon + 1).Trim();
                if (name == "production")
                    Assert.AreEqual("", value, line);
                else if (name == "environment" || name.EndsWith("Port", StringComparison.Ordinal))
                    Assert.AreEqual("0", value, line);
                else
                    Assert.AreEqual("", value, "The committed environment asset must stay empty: " + name);
            }

            Assert.IsTrue(started);
        }

        [Test]
        public void ProductionProfile_IsCompleteOnlyWithEveryValueAndARealProject()
        {
            Assert.IsTrue(Profile(LiveProject, IosApp, IosKey, AndroidApp, AndroidKey).IsComplete);

            Assert.IsTrue(new ClientProductionProfile().IsEmpty);
            Assert.IsFalse(new ClientProductionProfile().IsComplete);
            Assert.IsFalse(Profile("", IosApp, IosKey, AndroidApp, AndroidKey).IsComplete);
            Assert.IsFalse(Profile(LiveProject, " ", IosKey, AndroidApp, AndroidKey).IsComplete);
            Assert.IsFalse(Profile(LiveProject, IosApp, "", AndroidApp, AndroidKey).IsComplete);
            Assert.IsFalse(Profile(LiveProject, IosApp, IosKey, "", AndroidKey).IsComplete);
            Assert.IsFalse(Profile(LiveProject, IosApp, IosKey, AndroidApp, null).IsComplete);
            Assert.IsFalse(Profile(ClientProtocol.DemoProjectId, IosApp, IosKey, AndroidApp, AndroidKey).IsComplete);
            Assert.IsFalse(Profile("demo-other", IosApp, IosKey, AndroidApp, AndroidKey).IsComplete);
            Assert.IsFalse(Profile(LiveProject, IosApp, IosKey, AndroidApp, AndroidKey).IsEmpty);
        }

        [Test]
        public void Production_IsRefusedWhileTheSwitchIsOffOrTheProfileIsIncomplete()
        {
            foreach (var approved in new[] { false, true })
            foreach (var profile in new[] { false, true })
            foreach (var appConfiguration in new[] { false, true })
            foreach (var emulator in new[] { false, true })
            {
                var request = new ClientConnectionRequest(
                    ClientBackendEnvironment.Production, appConfiguration, emulator, profile);
                var expected = approved && profile
                    ? ClientConnectionDecision.ConnectToProduction
                    : ClientConnectionDecision.Refused;
                Assert.AreEqual(expected, ClientConnectionPolicy.Decide(request, approved),
                    "approved=" + approved + " profile=" + profile);
            }

            var complete = new ClientConnectionRequest(ClientBackendEnvironment.Production, true, true, true);
            Assert.AreEqual(ClientConnectionDecision.Refused, ClientConnectionPolicy.Decide(complete, false));
            Assert.AreEqual(ClientConnectionDecision.ConnectToProduction, ClientConnectionPolicy.Decide(complete), "the committed switch");
            Assert.AreEqual(
                ClientConnectionPolicy.ProductionDetail,
                ClientConnectionPolicy.Describe(ClientBackendEnvironment.Production, ClientConnectionDecision.Refused));
        }

        [Test]
        public void ProductionProfile_NeverOpensAnotherEnvironment()
        {
            foreach (ClientBackendEnvironment environment in Enum.GetValues(typeof(ClientBackendEnvironment)))
            {
                if (environment == ClientBackendEnvironment.Production)
                    continue;
                var without = ClientConnectionPolicy.Decide(new ClientConnectionRequest(environment, true, true, false), true);
                var with = ClientConnectionPolicy.Decide(new ClientConnectionRequest(environment, true, true, true), true);
                Assert.AreEqual(without, with, environment.ToString());
                Assert.AreNotEqual(ClientConnectionDecision.ConnectToProduction, with, environment.ToString());
            }

            Assert.AreEqual(ClientConnectionDecision.Refused,
                ClientConnectionPolicy.Decide(new ClientConnectionRequest((ClientBackendEnvironment)99, true, true, true), true));
        }

        [Test]
        public void ProductionRefusalReasons_NameTheSwitchAndTheProfile()
        {
            var empty = new ClientConnectionRequest(ClientBackendEnvironment.Production, false, false, false);
            var complete = new ClientConnectionRequest(ClientBackendEnvironment.Production, false, false, true);

            CollectionAssert.AreEqual(
                new[] { ClientConnectionPolicy.ProductionNotApprovedReason, ClientConnectionPolicy.ProductionProfileReason },
                ClientConnectionPolicy.ProductionRefusalReasons(empty, false));
            CollectionAssert.AreEqual(
                new[] { ClientConnectionPolicy.ProductionNotApprovedReason },
                ClientConnectionPolicy.ProductionRefusalReasons(complete, false));
            CollectionAssert.AreEqual(
                new[] { ClientConnectionPolicy.ProductionProfileReason },
                ClientConnectionPolicy.ProductionRefusalReasons(empty, true));
            Assert.IsEmpty(ClientConnectionPolicy.ProductionRefusalReasons(complete, true));
            Assert.IsEmpty(ClientConnectionPolicy.ProductionRefusalReasons(ClientConnectionRequest.Unconfigured, false));
        }

        [Test]
        public void Report_WithoutAnAsset_IsOfflineAndNamesTheSource()
        {
            var report = ClientEnvironmentReport.Build(null, ClientEnvironmentSource.BuiltInDefault, false);

            StringAssert.Contains("Environment: Unconfigured", report);
            StringAssert.Contains("Decision: StayOffline", report);
            StringAssert.Contains("built-in default", report);
            StringAssert.Contains("ProductionApproved switch: off", report);
        }

        [Test]
        public void Settings_EmptyProductionProfileIsRefusedEvenWhenApproved()
        {
            var settings = Settings(ClientBackendEnvironment.Production);
            try
            {
                var request = settings.ToRequest();
                Assert.IsFalse(request.HasProductionProfile);
                Assert.AreEqual(ClientConnectionDecision.Refused, ClientConnectionPolicy.Decide(request));
                Assert.AreEqual(ClientConnectionDecision.Refused, ClientConnectionPolicy.Decide(request, true));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void Settings_CompleteProductionProfileConnectsOnlyWithTheSwitch()
        {
            var settings = Settings(ClientBackendEnvironment.Production);
            try
            {
                settings.ConfigureProduction(LiveProject, IosApp, IosKey, AndroidApp, AndroidKey);
                var request = settings.ToRequest();
                Assert.IsTrue(request.HasProductionProfile);
                Assert.AreEqual(ClientConnectionDecision.ConnectToProduction, ClientConnectionPolicy.Decide(request), "the committed switch");
                Assert.AreEqual(ClientConnectionDecision.Refused, ClientConnectionPolicy.Decide(request, false));
                Assert.AreEqual(ClientConnectionDecision.ConnectToProduction, ClientConnectionPolicy.Decide(request, true));
                Assert.AreEqual(LiveProject, settings.ConnectionProjectId);
                Assert.IsFalse(ClientLocalEmulatorSecurity.TryValidate(settings, out _));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void Settings_EmulatorUsesItsOwnValuesNotTheProductionProfile()
        {
            var settings = Emulator("127.0.0.1", ClientProtocol.DemoProjectId);
            try
            {
                settings.ConfigureProduction(LiveProject, IosApp, IosKey, AndroidApp, AndroidKey);
                Assert.AreEqual(ClientProtocol.DemoProjectId, settings.ConnectionProjectId);
                Assert.AreEqual("local-app", settings.ConnectionAppId);
                Assert.AreEqual(ClientConnectionDecision.ConnectToEmulator, ClientConnectionPolicy.Decide(settings.ToRequest(), true));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void LocalEmulator_OnlyDemoProjectOnLoopback()
        {
            var good = Emulator("127.0.0.1", ClientProtocol.DemoProjectId);
            var otherProject = Emulator("127.0.0.1", LiveProject);
            var lanHost = Emulator("192.168.1.20", ClientProtocol.DemoProjectId);
            try
            {
                Assert.IsTrue(ClientLocalEmulatorSecurity.TryValidate(good, out _));
                string fault;
                Assert.IsFalse(ClientLocalEmulatorSecurity.TryValidate(otherProject, out fault));
                Assert.AreEqual(ClientLocalEmulatorSecurity.InvalidProjectDetail, fault);
                Assert.IsFalse(ClientLocalEmulatorSecurity.TryValidate(lanHost, out fault));
                Assert.AreEqual(ClientLocalEmulatorSecurity.NonLoopbackDetail, fault);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(good);
                UnityEngine.Object.DestroyImmediate(otherProject);
                UnityEngine.Object.DestroyImmediate(lanHost);
            }
        }

        [Test]
        public void Report_NeverPrintsConfigurationValues()
        {
            var production = Settings(ClientBackendEnvironment.Production);
            var emulator = Emulator("127.0.0.1", ClientProtocol.DemoProjectId);
            try
            {
                production.ConfigureProduction(LiveProject, IosApp, IosKey, AndroidApp, AndroidKey);
                emulator.ConfigureProduction(LiveProject, IosApp, IosKey, AndroidApp, AndroidKey);
                foreach (var report in new[]
                {
                    ClientEnvironmentReport.Build(production, ClientEnvironmentSource.Local, false),
                    ClientEnvironmentReport.Build(production, ClientEnvironmentSource.Local, true),
                    ClientEnvironmentReport.Build(emulator, ClientEnvironmentSource.Local, false)
                })
                {
                    foreach (var secret in new[] { LiveProject, IosApp, IosKey, AndroidApp, AndroidKey, "local-app", "fake-api-key" })
                        StringAssert.DoesNotContain(secret, report);
                    StringAssert.Contains(ClientEnvironmentReport.NoValuesNote, report);
                }

                var refused = ClientEnvironmentReport.Build(production, ClientEnvironmentSource.Local, false);
                StringAssert.Contains("Decision: Refused", refused);
                StringAssert.Contains(ClientConnectionPolicy.ProductionNotApprovedReason, refused);
                StringAssert.Contains("LocalClientEnvironment", refused);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(production);
                UnityEngine.Object.DestroyImmediate(emulator);
            }
        }

        /// <summary>
        /// Whether a call may go out is asked in one place (ClientReadAuthorization, ClientCommandAuthorization), which knows
        /// the live server. A screen or store that asks for the local server by itself is dead on the live one
        /// (31 Dec: every job was refused there).
        /// </summary>
        [Test]
        public void NoScreen_AsksForTheLocalServerByItself()
        {
            var root = System.IO.Path.Combine(Application.dataPath, "Game");
            var found = new System.Collections.Generic.List<string>();
            foreach (var file in System.IO.Directory.GetFiles(root, "*.cs", System.IO.SearchOption.AllDirectories))
            {
                var path = file.Replace('\\', '/');
                if (path.Contains("/Game/Tests/") || path.Contains("/Game/Editor/") || path.Contains("/Game/Backend/"))
                    continue;
                var text = System.IO.File.ReadAllText(file);
                if (text.Contains("ClientLocalEmulatorSecurity") || text.Contains("ClientConnectionDecision.ConnectToEmulator"))
                    found.Add(System.IO.Path.GetFileName(file));
            }

            CollectionAssert.IsEmpty(found);
        }

        static ClientProductionProfile Profile(string project, string iosApp, string iosKey, string androidApp, string androidKey)
        {
            var profile = new ClientProductionProfile();
            profile.Configure(project, iosApp, iosKey, androidApp, androidKey);
            return profile;
        }

        static ClientEnvironmentSettings Settings(ClientBackendEnvironment environment)
        {
            var settings = ScriptableObject.CreateInstance<ClientEnvironmentSettings>();
            settings.Configure(environment);
            return settings;
        }

        static ClientEnvironmentSettings Emulator(string host, string project)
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
            return settings;
        }
    }
}
