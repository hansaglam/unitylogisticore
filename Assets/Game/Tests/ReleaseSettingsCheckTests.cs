using System.Collections.Generic;
using System.IO;
using System.Linq;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using NUnit.Framework;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The release check's rules (LogistiCore/Release/Check Release Settings) on hand-made snapshots, plus the
    /// committed version settings. Pure: no PlayerSettings are read or written.
    /// </summary>
    public sealed class ReleaseSettingsCheckTests
    {
        static ReleaseSettingsSnapshot Ready()
        {
            return new ReleaseSettingsSnapshot
            {
                BundleVersion = "2.0.0",
                AndroidVersionCode = 200,
                IosBuildNumber = "1",
                AndroidApplicationId = ReleaseSettingsCheck.ApplicationId,
                IosApplicationId = ReleaseSettingsCheck.ApplicationId,
                UseCustomKeystore = true,
                KeystoreName = "/Users/someone/Keys/upload.jks",
                KeyaliasName = "upload",
                AppleTeamId = "TEAM",
                ShowSplashScreen = true,
                ShowUnityLogo = false,
                SplashLogoCount = 1,
                IosTargetDevice = ReleaseSettingsCheck.IphoneOnly,
                Environment = ClientBackendEnvironment.Production,
                IosApplicationIconSet = true,
                IosMarketingIconSet = true,
                AndroidIconKindsAvailable = true,
                AndroidLegacyIconSet = true,
                AndroidAdaptiveIconSet = true
            };
        }

        static ReleaseCheckLine Line(ReleaseSettingsSnapshot snapshot, string name)
        {
            return ReleaseSettingsCheck.Evaluate(snapshot).Single(l => l.Name == name);
        }

        [Test]
        public void ReadySettings_AreAllOk()
        {
            var lines = ReleaseSettingsCheck.Evaluate(Ready());
            Assert.AreEqual(12, lines.Count);
            CollectionAssert.AreEqual(Enumerable.Repeat(ReleaseCheckStatus.Ok, 12), lines.Select(l => l.Status),
                ReleaseSettingsCheck.Format(lines));
            StringAssert.StartsWith("[LogistiCore] Release settings: 12 OK, 0 MISSING, 0 DECIDE",
                ReleaseSettingsCheck.Format(lines));
        }

        [TestCase("2.0.0", "Ok")]
        [TestCase("1.0.33", "Ok")]
        [TestCase("1.0.32", "Missing")]
        [TestCase("1.0.4", "Missing")]
        [TestCase("1.0", "Missing")]
        [TestCase("2.0", "Missing")]
        [TestCase("2.0.0-beta", "Missing")]
        [TestCase("02.0.0", "Missing")]
        [TestCase("", "Missing")]
        public void Version_IsMajorMinorPatchAboveTheLiveApp(string version, string expected)
        {
            var s = Ready();
            s.BundleVersion = version;
            Assert.AreEqual(expected, Line(s, "Version").Status.ToString());
        }

        [TestCase(1, "Missing")]
        [TestCase(33, "Missing")]
        [TestCase(34, "Ok")]
        [TestCase(200, "Ok")]
        public void AndroidVersionCode_MustBeAboveThirtyThree(int code, string expected)
        {
            var s = Ready();
            s.AndroidVersionCode = code;
            Assert.AreEqual(expected, Line(s, "Android versionCode").Status.ToString());
        }

        [TestCase("0", "Missing")]
        [TestCase("", "Missing")]
        [TestCase("-5", "Missing")]
        [TestCase("2a", "Missing")]
        [TestCase("1", "Ok")]
        [TestCase("2", "Ok")]
        [TestCase("201", "Ok")]
        public void IosBuild_IsAPositiveInteger(string build, string expected)
        {
            var s = Ready();
            s.IosBuildNumber = build;
            Assert.AreEqual(expected, Line(s, "iOS build number").Status.ToString());
        }

        /// <summary>
        /// The owner's rule (21 Dec): iOS build restarts at 1 per version, so it need not match the Android
        /// versionCode.
        /// </summary>
        [Test]
        public void IosBuild_DoesNotFollowTheAndroidVersionCode()
        {
            var s = Ready();
            s.AndroidVersionCode = 200;
            s.IosBuildNumber = "1";
            var line = Line(s, "iOS build number");
            Assert.AreEqual(ReleaseCheckStatus.Ok, line.Status);
            StringAssert.DoesNotContain("versionCode", line.Detail);
        }

        [Test]
        public void ApplicationIds_MustStayTheLiveId()
        {
            var s = Ready();
            s.AndroidApplicationId = "com.DefaultCompany.2D-URP";
            s.IosApplicationId = "com.ethemsincar.logisticore2";
            Assert.AreEqual(ReleaseCheckStatus.Missing, Line(s, "Android application id").Status);
            Assert.AreEqual(ReleaseCheckStatus.Missing, Line(s, "iOS bundle id").Status);
        }

        [Test]
        public void Keystore_ShowsOnlyTheFileNameAndAlias()
        {
            var line = Line(Ready(), "Android keystore");
            Assert.AreEqual(ReleaseCheckStatus.Ok, line.Status);
            Assert.AreEqual("upload.jks, alias upload", line.Detail);
            StringAssert.DoesNotContain("/Users", line.Detail);

            var s = Ready();
            s.UseCustomKeystore = false;
            Assert.AreEqual(ReleaseCheckStatus.Missing, Line(s, "Android keystore").Status);
            s = Ready();
            s.KeyaliasName = "";
            Assert.AreEqual(ReleaseCheckStatus.Missing, Line(s, "Android keystore").Status);
        }

        [Test]
        public void Snapshot_HasNoPasswordField()
        {
            var names = typeof(ReleaseSettingsSnapshot).GetFields().Select(f => f.Name.ToLowerInvariant());
            Assert.IsFalse(names.Any(n => n.Contains("pass")), string.Join(", ", names));
        }

        [Test]
        public void Splash_NeedsTheUnityLogoOffAndAnOwnLogo()
        {
            var s = Ready();
            s.ShowUnityLogo = true;
            Assert.AreEqual(ReleaseCheckStatus.Missing, Line(s, "Splash logo").Status);
            s = Ready();
            s.SplashLogoCount = 0;
            Assert.AreEqual(ReleaseCheckStatus.Missing, Line(s, "Splash logo").Status);
            s.ShowSplashScreen = false;
            Assert.AreEqual(ReleaseCheckStatus.Ok, Line(s, "Splash logo").Status);
        }

        [Test]
        public void TeamIdTargetDeviceAndEnvironment()
        {
            var s = Ready();
            s.AppleTeamId = " ";
            s.IosTargetDevice = "iPhoneAndiPad";
            s.Environment = ClientBackendEnvironment.Unconfigured;
            Assert.AreEqual(ReleaseCheckStatus.Missing, Line(s, "Apple team id").Status);
            Assert.AreEqual(ReleaseCheckStatus.Decide, Line(s, "iOS target device").Status);
            var environment = Line(s, "Client environment");
            Assert.AreEqual(ReleaseCheckStatus.Missing, environment.Status);
            StringAssert.Contains("Unconfigured from ClientEnvironment", environment.Detail);
            s.Environment = ClientBackendEnvironment.LocalEmulator;
            s.HasLocalEnvironment = true;
            StringAssert.Contains("LocalEmulator from LocalClientEnvironment", Line(s, "Client environment").Detail);
        }

        [Test]
        public void Icons()
        {
            var s = Ready();
            s.IosMarketingIconSet = false;
            Assert.AreEqual(ReleaseCheckStatus.Missing, Line(s, "iOS app icon").Status);
            s = Ready();
            s.AndroidAdaptiveIconSet = false;
            Assert.AreEqual(ReleaseCheckStatus.Ok, Line(s, "Android app icon").Status);
            s.AndroidLegacyIconSet = false;
            Assert.AreEqual(ReleaseCheckStatus.Missing, Line(s, "Android app icon").Status);
            s = Ready();
            s.AndroidIconKindsAvailable = false;
            Assert.AreEqual(ReleaseCheckStatus.Missing, Line(s, "Android app icon").Status);
        }

        [Test]
        public void Format_CountsEachStatus()
        {
            var s = Ready();
            s.AndroidVersionCode = 1;
            s.IosBuildNumber = "0";
            s.IosTargetDevice = "iPhoneAndiPad";
            var text = ReleaseSettingsCheck.Format(ReleaseSettingsCheck.Evaluate(s));
            StringAssert.StartsWith("[LogistiCore] Release settings: 9 OK, 2 MISSING, 1 DECIDE", text);
            StringAssert.Contains("\nMISSING  Android versionCode: 1 must be above the live 33", text);
            StringAssert.Contains("\nMISSING  iOS build number: '0' is not set", text);
            StringAssert.Contains("\nDECIDE   iOS target device: iPhoneAndiPad", text);
        }

        /// <summary>
        /// The committed player settings carry the owner's numbers (21 Dec): version 2.0.0, Android versionCode 200
        /// (live is 33), iOS build 2 (1 Jan 2027: build 1 is used), iPhone only, the live ids and the owner's Apple Team ID. The check accepts all
        /// of them.
        /// </summary>
        [Test]
        public void CommittedProjectSettings_HaveTheOwnersV2Numbers()
        {
            var values = ReadPlayerSettings("ProjectSettings/ProjectSettings.asset");
            Assert.AreEqual("2.0.0", values["bundleVersion"]);
            Assert.AreEqual("200", values["AndroidBundleVersionCode"]);
            Assert.AreEqual("2", values["buildNumber.iPhone"], "build 1 went to TestFlight on 1 Jan 2027");
            Assert.AreEqual("0", values["targetDevice"], "iOSTargetDevice.iPhoneOnly is 0");
            Assert.AreEqual(ReleaseSettingsCheck.ApplicationId, values["applicationIdentifier.Android"]);
            Assert.AreEqual(ReleaseSettingsCheck.ApplicationId, values["applicationIdentifier.iPhone"]);
            Assert.AreEqual("BJ24XW4P9M", values["appleDeveloperTeamID"]);
            var s = Ready();
            s.BundleVersion = values["bundleVersion"];
            s.AndroidVersionCode = int.Parse(values["AndroidBundleVersionCode"]);
            s.IosBuildNumber = values["buildNumber.iPhone"];
            s.IosTargetDevice = ReleaseSettingsCheck.IphoneOnly;
            s.AppleTeamId = values["appleDeveloperTeamID"];
            Assert.AreEqual(ReleaseCheckStatus.Ok, Line(s, "Version").Status);
            Assert.AreEqual(ReleaseCheckStatus.Ok, Line(s, "Android versionCode").Status);
            Assert.AreEqual(ReleaseCheckStatus.Ok, Line(s, "iOS build number").Status);
            Assert.AreEqual(ReleaseCheckStatus.Ok, Line(s, "iOS target device").Status);
            Assert.AreEqual(ReleaseCheckStatus.Ok, Line(s, "Apple team id").Status);
            Assert.AreEqual("", values["cloudProjectId"]);
            Assert.AreEqual("", values["organizationId"]);
        }

        static Dictionary<string, string> ReadPlayerSettings(string path)
        {
            var values = new Dictionary<string, string>();
            string parent = null;
            foreach (var raw in File.ReadAllLines(path))
            {
                if (raw.StartsWith("  ") && !raw.StartsWith("   ") && raw.Contains(":"))
                {
                    var colon = raw.IndexOf(':');
                    var key = raw.Substring(2, colon - 2);
                    var value = raw.Substring(colon + 1).Trim();
                    parent = value.Length == 0 ? key : null;
                    values[key] = value;
                }
                else if (parent != null && raw.StartsWith("    ") && !raw.StartsWith("     ") && raw.Contains(":"))
                {
                    var colon = raw.IndexOf(':');
                    values[parent + "." + raw.Substring(4, colon - 4)] = raw.Substring(colon + 1).Trim();
                }
            }

            return values;
        }
    }
}
