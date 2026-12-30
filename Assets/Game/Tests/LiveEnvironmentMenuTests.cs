using System.IO;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The menu that connects this computer to the live server (31 Dec 2026). Every value here is made up; the files are
    /// written outside Assets, so Firebase's own importer never sees them.
    /// </summary>
    public class LiveEnvironmentMenuTests
    {
        const string Id = "com.example.game";
        const string Project = "project-under-test";
        const string Sender = "000000000000";
        const string IosApp = "1:000000000000:ios:00000000000000aa";
        const string AndroidApp = "1:000000000000:android:00000000000000bb";
        const string OldApp = "1:000000000000:android:00000000000000cc";
        const string Files = "Temp/LiveEnvironmentMenuTests";
        const string AssetFolder = "Assets/LiveEnvironmentMenuTests";
        const string AssetPath = AssetFolder + "/Local.asset";
        static readonly string IosKey = "AIza" + new string('1', 35);
        static readonly string AndroidKey = "AIza" + new string('2', 35);
        static readonly string OldKey = "AIza" + new string('3', 35);

        [SetUp]
        [TearDown]
        public void Clean()
        {
            if (Directory.Exists(Files))
                Directory.Delete(Files, true);
            if (AssetDatabase.IsValidFolder(AssetFolder))
                AssetDatabase.DeleteAsset(AssetFolder);
        }

        static string Plist(string bundle = Id, string project = Project, string sender = Sender, string app = IosApp, string key = null)
        {
            return "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n"
                + "<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n"
                + "<plist version=\"1.0\"><dict><key>API_KEY</key><string>" + (key ?? IosKey) + "</string>"
                + "<key>GCM_SENDER_ID</key><string>" + sender + "</string><key>BUNDLE_ID</key><string>" + bundle + "</string>"
                + "<key>PROJECT_ID</key><string>" + project + "</string><key>IS_ADS_ENABLED</key><false/>"
                + "<key>GOOGLE_APP_ID</key><string>" + app + "</string></dict></plist>";
        }

        static string Services(string package = Id, string project = Project, string sender = Sender, string app = AndroidApp, string key = null)
        {
            return "{\"project_info\":{\"project_number\":\"" + sender + "\",\"project_id\":\"" + project + "\",\"storage_bucket\":\"x\"},"
                + "\"client\":[" + App("com.anonymous.old", OldApp, OldKey) + "," + App(package, app, key ?? AndroidKey) + "],\"configuration_version\":\"1\"}";
        }

        static string App(string package, string app, string key)
        {
            return "{\"client_info\":{\"mobilesdk_app_id\":\"" + app + "\",\"android_client_info\":{\"package_name\":\"" + package + "\"}},"
                + "\"oauth_client\":[{\"client_id\":\"x\",\"client_type\":3}],\"api_key\":[{\"current_key\":\"" + key + "\"}],\"services\":{}}";
        }

        static void WriteFiles()
        {
            Directory.CreateDirectory(Files);
            File.WriteAllText(Files + "/" + LiveEnvironmentMenu.PlistName, Plist());
            File.WriteAllText(Files + "/" + LiveEnvironmentMenu.ServicesName, Services());
        }

        [Test]
        public void Read_TakesTheGamesOwnAndroidApp_NotTheOldTrialAppBeforeIt()
        {
            LiveEnvironmentMenu.LiveValues values;
            Assert.AreEqual("", LiveEnvironmentMenu.Read(Plist(), Services(), Id, Id, out values));
            Assert.AreEqual(Project, values.ProjectId);
            Assert.AreEqual(Sender, values.SenderId);
            Assert.AreEqual(IosApp, values.IosAppId);
            Assert.AreEqual(IosKey, values.IosApiKey);
            Assert.AreEqual(AndroidApp, values.AndroidAppId);
            Assert.AreEqual(AndroidKey, values.AndroidApiKey);
        }

        [Test]
        public void Read_RefusesFilesThatAreWrongOrDoNotBelongTogether_AndNamesNoValue()
        {
            var cases = new[]
            {
                new[] { "not a plist", Services(), "GoogleService-Info.plist" },
                new[] { Plist(), "not json", "google-services.json" },
                new[] { Plist(), "{}", "google-services.json" },
                new[] { Plist(bundle: "com.other"), Services(), "BUNDLE_ID" },
                new[] { Plist(), Services(package: "com.other"), "package_name" },
                new[] { Plist(project: "demo-x"), Services(project: "demo-x"), "PROJECT_ID" },
                new[] { Plist(), Services(project: "another-project"), "aynı Firebase projesine" },
                new[] { Plist(), Services(sender: "111111111111"), "aynı Firebase projesine" },
                new[] { Plist(sender: ""), Services(sender: ""), "GCM_SENDER_ID" },
                new[] { Plist(app: AndroidApp), Services(), "GOOGLE_APP_ID" },
                new[] { Plist(key: "short"), Services(), "API_KEY" },
                new[] { Plist(), Services(app: "1:111111111111:android:00000000000000bb"), "mobilesdk_app_id" },
                new[] { Plist(), Services(key: ""), "current_key" }
            };
            foreach (var one in cases)
            {
                LiveEnvironmentMenu.LiveValues values;
                var problem = LiveEnvironmentMenu.Read(one[0], one[1], Id, Id, out values);
                StringAssert.Contains(one[2], problem);
                Assert.IsNull(values.ProjectId, one[2]);
                foreach (var secret in new[] { IosKey, AndroidKey, OldKey, IosApp, AndroidApp, Project, Sender })
                    StringAssert.DoesNotContain(secret, problem);
            }
        }

        [Test]
        public void Connect_WritesTheLiveEnvironment_AndDisconnectTurnsItOff()
        {
            AssetDatabase.CreateFolder("Assets", "LiveEnvironmentMenuTests");
            WriteFiles();
            string asked = null;
            Assert.AreEqual("", LiveEnvironmentMenu.Connect(Files, AssetPath, Id, Id, project => { asked = project; return true; }));
            Assert.AreEqual(Project, asked, "the owner sees which project before saying yes");

            var saved = File.ReadAllText(AssetPath);
            foreach (var value in new[] { Project, Sender, IosApp, IosKey, AndroidApp, AndroidKey })
                StringAssert.Contains(value, saved);
            StringAssert.DoesNotContain(OldApp, saved);
            var settings = AssetDatabase.LoadAssetAtPath<ClientEnvironmentSettings>(AssetPath);
            Assert.AreEqual(ClientConnectionDecision.ConnectToProduction, ClientConnectionPolicy.Decide(settings.ToRequest(), true));
            Assert.AreEqual(Project, settings.ConnectionProjectId);
            Assert.AreEqual(Sender, settings.ConnectionMessagingSenderId);

            Assert.IsTrue(LiveEnvironmentMenu.Disconnect(AssetPath));
            StringAssert.Contains("environment: 0", File.ReadAllText(AssetPath));
            Assert.AreEqual(ClientBackendEnvironment.Unconfigured, settings.Environment);
            Assert.IsFalse(LiveEnvironmentMenu.Disconnect(AssetPath), "already off");
        }

        [Test]
        public void Connect_WritesNothing_WhenAFileIsMissingOrDoubledOrTheOwnerSaysNo()
        {
            AssetDatabase.CreateFolder("Assets", "LiveEnvironmentMenuTests");
            StringAssert.Contains("bulunamadı", LiveEnvironmentMenu.Connect(Files, AssetPath, Id, Id, _ => true));
            WriteFiles();
            Assert.IsNull(LiveEnvironmentMenu.Connect(Files, AssetPath, Id, Id, _ => false));
            Directory.CreateDirectory(Files + "/copy");
            File.WriteAllText(Files + "/copy/" + LiveEnvironmentMenu.PlistName, Plist());
            StringAssert.Contains("2 yerde", LiveEnvironmentMenu.Connect(Files, AssetPath, Id, Id, _ => true));
            Assert.IsFalse(File.Exists(AssetPath));
            Assert.IsFalse(LiveEnvironmentMenu.Disconnect(AssetPath), "nothing to turn off");
        }

        [Test]
        public void TheEmulatorValuesOfADeveloperStay()
        {
            var settings = ScriptableObject.CreateInstance<ClientEnvironmentSettings>();
            try
            {
                settings.Configure(ClientBackendEnvironment.LocalEmulator, "demo-logisticore-local", "local-app", "fake-api-key",
                    "127.0.0.1", 8080, 9099, "http://127.0.0.1:5001", "us-central1");
                LiveEnvironmentMenu.LiveValues values;
                LiveEnvironmentMenu.Read(Plist(), Services(), Id, Id, out values);
                LiveEnvironmentMenu.Fill(settings, values);
                Assert.AreEqual(ClientBackendEnvironment.Production, settings.Environment);
                LiveEnvironmentMenu.Turn(settings, ClientBackendEnvironment.LocalEmulator);
                Assert.AreEqual("demo-logisticore-local", settings.ConnectionProjectId);
                Assert.AreEqual(8080, settings.EmulatorFirestorePort);
                Assert.AreEqual("http://127.0.0.1:5001", settings.FunctionsEmulatorOrigin);
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void TheFilesAndTheLocalEnvironment_AreGitignored()
        {
            var ignored = File.ReadAllLines(".gitignore");
            CollectionAssert.Contains(ignored, LiveEnvironmentMenu.PlistName);
            CollectionAssert.Contains(ignored, LiveEnvironmentMenu.ServicesName);
            CollectionAssert.Contains(ignored, "/" + ClientEnvironmentAssetSetup.LocalAssetPath);
        }
    }
}
