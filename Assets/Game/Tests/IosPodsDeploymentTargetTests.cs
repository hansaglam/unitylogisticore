using LogistiCore.EditorTools;
using NUnit.Framework;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The Podfile text change behind the iOS build's pod deployment targets (Xcode 27.3 refuses pod targets below
    /// iOS 15.0). Engine-free: only the text transform.
    /// </summary>
    public class IosPodsDeploymentTargetTests
    {
        // As the External Dependency Manager 1.2.186 writes it (GenPodfile: source lines, platform, use_frameworks
        // static, one target block per Unity target).
        const string Generated =
            "source 'https://cdn.cocoapods.org/'\n" +
            "\n" +
            "platform :ios, '15.0'\n" +
            "\n" +
            "target 'UnityFramework' do\n" +
            "  pod 'Firebase/Auth', '12.6.0'\n" +
            "  pod 'Firebase/Firestore', '12.6.0'\n" +
            "end\n" +
            "target 'Unity-iPhone' do\n" +
            "end\n" +
            "use_frameworks! :linkage => :static\n";

        [Test]
        public void CallbackRunsBetweenTheResolversPodfileAndPodInstall()
        {
            // Google.IOSResolver 1.2.186: BUILD_ORDER_GEN_PODFILE = 40, BUILD_ORDER_INSTALL_PODS = 50.
            Assert.Greater(IosPodsDeploymentTarget.CallbackOrder, 40);
            Assert.Less(IosPodsDeploymentTarget.CallbackOrder, 50);
        }

        [Test]
        public void NewPodfile_GetsOnePostInstallBlockAtTheEnd_RaisingTargetsBelowTheMinimum()
        {
            var patched = IosPodsDeploymentTarget.Patch(Generated, "15.0");

            Assert.IsTrue(patched.StartsWith(Generated), "the generated lines are kept as they are");
            Assert.AreEqual(1, Count(patched, "post_install do"), "one post_install block");
            Assert.AreEqual(1, Count(patched, IosPodsDeploymentTarget.Marker));
            StringAssert.Contains("post_install do |installer|\n  " + IosPodsDeploymentTarget.Marker + "\n", patched);
            StringAssert.Contains("installer.pods_project.targets.each do |logisticore_target|", patched);
            StringAssert.Contains("Gem::Version.new(logisticore_current) < Gem::Version.new('15.0')", patched);
            StringAssert.Contains("logisticore_config.build_settings['IPHONEOS_DEPLOYMENT_TARGET'] = '15.0'", patched);
            Assert.IsTrue(patched.EndsWith("end\n"), "the block is closed");
        }

        [Test]
        public void SecondPass_ChangesNothing()
        {
            var once = IosPodsDeploymentTarget.Patch(Generated, "15.0");
            var twice = IosPodsDeploymentTarget.Patch(once, "15.0");

            Assert.AreEqual(once, twice);
            Assert.AreEqual(1, Count(twice, "post_install do"));
        }

        [Test]
        public void ExistingPostInstall_IsMergedNotDuplicated_AndKeepsItsOwnLines()
        {
            var existing = Generated +
                "post_install do |installer|\n" +
                "  installer.pods_project.targets.each do |t|\n" +
                "    t.build_configurations.each { |c| c.build_settings['ENABLE_BITCODE'] = 'NO' }\n" +
                "  end\n" +
                "end\n";

            var patched = IosPodsDeploymentTarget.Patch(existing, "15.0");

            Assert.AreEqual(1, Count(patched, "post_install do"), "CocoaPods allows one post_install");
            Assert.AreEqual(1, Count(patched, IosPodsDeploymentTarget.Marker));
            StringAssert.Contains("post_install do |installer|\n  " + IosPodsDeploymentTarget.Marker + "\n", patched);
            StringAssert.Contains("c.build_settings['ENABLE_BITCODE'] = 'NO'", patched, "the block's own lines stay");
            Assert.Less(patched.IndexOf(IosPodsDeploymentTarget.Marker), patched.IndexOf("ENABLE_BITCODE"), "inside the block, before its lines");
            Assert.IsTrue(patched.EndsWith("  end\nend\n"), "the block's end is unchanged");
            Assert.AreEqual(patched, IosPodsDeploymentTarget.Patch(patched, "15.0"), "and a second pass changes nothing");
        }

        [Test]
        public void ExistingPostInstall_UsesTheBlocksOwnParameterName()
        {
            var existing = Generated + "post_install do |installer_representation|\n  puts 'x'\nend\n";

            var patched = IosPodsDeploymentTarget.Patch(existing, "15.0");

            StringAssert.Contains("installer_representation.pods_project.targets.each", patched);
            Assert.AreEqual(1, Count(patched, "post_install do"));
        }

        [Test]
        public void MinimumThatIsNotAVersion_ChangesNothing()
        {
            Assert.AreEqual(Generated, IosPodsDeploymentTarget.Patch(Generated, ""));
            Assert.AreEqual(Generated, IosPodsDeploymentTarget.Patch(Generated, null));
            Assert.AreEqual(Generated, IosPodsDeploymentTarget.Patch(Generated, "15.0'; system('x')"));
        }

        [Test]
        public void TheMinimumComesThrough()
        {
            var patched = IosPodsDeploymentTarget.Patch(Generated, "16.4");

            StringAssert.Contains("Gem::Version.new('16.4')", patched);
            StringAssert.Contains("= '16.4'", patched);
        }

        static int Count(string text, string part)
        {
            var count = 0;
            for (var i = text.IndexOf(part, System.StringComparison.Ordinal); i >= 0; i = text.IndexOf(part, i + part.Length, System.StringComparison.Ordinal))
                count++;
            return count;
        }
    }
}
