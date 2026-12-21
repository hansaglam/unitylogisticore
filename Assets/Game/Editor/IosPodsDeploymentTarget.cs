using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// Raises every CocoaPods target whose iOS deployment target is below the player's minimum
    /// (<see cref="PlayerSettings.iOS"/> targetOSVersionString, 15.0) to that minimum. Firebase's pods (BoringSSL-GRPC,
    /// gRPC-C++, gRPC-Core, leveldb-library, nanopb, abseil, GoogleUtilities, ...) ship podspecs for iOS 9-12, and
    /// Xcode 27.3 refuses a deployment target below 15.0 ("the range of supported deployment target versions is
    /// 15.0 to 27.3.x"), so the generated workspace did not build until IPHONEOS_DEPLOYMENT_TARGET=15.0 was passed
    /// by hand.
    ///
    /// The fix is a Podfile post_install hook. It has to be in the Podfile before pod install runs, so this runs
    /// between the External Dependency Manager's two iOS build callbacks (com.google.external-dependency-manager
    /// 1.2.186, Google.IOSResolver.dll, private constants read from the assembly):
    /// BUILD_ORDER_GEN_PODFILE = 40 (OnPostProcessGenPodfile writes &lt;build&gt;/Podfile) and
    /// BUILD_ORDER_INSTALL_PODS = 50 (OnPostProcessInstallPods runs pod install). iOS builds only.
    /// </summary>
    public static class IosPodsDeploymentTarget
    {
        /// <summary>After the resolver's BUILD_ORDER_GEN_PODFILE (40), before its BUILD_ORDER_INSTALL_PODS (50).</summary>
        public const int CallbackOrder = 45;

        /// <summary>Marks the hook's lines in the Podfile, so a second pass (an append build) adds nothing.</summary>
        public const string Marker = "# LogistiCore: raise pod deployment targets to the player's minimum iOS version";

        static readonly Regex PostInstall = new Regex(@"^([ \t]*)post_install[ \t]+do(?:[ \t]*\|[ \t]*(\w+)[ \t]*\|)?[ \t]*\r?$", RegexOptions.Multiline);
        static readonly Regex Version = new Regex(@"^\d+(\.\d+){0,2}$");

        [PostProcessBuild(CallbackOrder)]
        public static void OnPostprocessBuild(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS)
                return;
            var podfile = Path.Combine(path, "Podfile");
            if (!File.Exists(podfile))
            {
                Debug.LogWarning("LogistiCore: no Podfile in the iOS build (EDM4U Podfile generation off?); pod deployment targets not raised.");
                return;
            }

            var minimum = PlayerSettings.iOS.targetOSVersionString;
            var text = File.ReadAllText(podfile);
            var patched = Patch(text, minimum);
            if (patched == text)
                return;
            File.WriteAllText(podfile, patched, new UTF8Encoding(false));
            Debug.Log("LogistiCore: Podfile post_install raises pod deployment targets below iOS " + minimum + ".");
        }

        /// <summary>
        /// The Podfile with the hook: unchanged when the marker is already there or the minimum is not a version;
        /// merged into an existing post_install block (CocoaPods allows only one); otherwise a new block at the end.
        /// </summary>
        public static string Patch(string podfile, string minimum)
        {
            podfile = podfile ?? "";
            if (podfile.Contains(Marker) || string.IsNullOrEmpty(minimum) || !Version.IsMatch(minimum.Trim()))
                return podfile;
            minimum = minimum.Trim();

            var match = PostInstall.Match(podfile);
            if (match.Success)
            {
                var indent = match.Groups[1].Value;
                var installer = match.Groups[2].Success ? match.Groups[2].Value : "installer";
                var head = indent + "post_install do |" + installer + "|";
                var body = Body(installer, minimum, indent + "  ");
                // The rest starts with the head line's own line break; the block's first line follows the hook.
                var rest = podfile.Substring(match.Index + match.Length);
                if (rest.StartsWith("\n"))
                    rest = rest.Substring(1);
                return podfile.Substring(0, match.Index) + head + "\n" + body + rest;
            }

            var builder = new StringBuilder(podfile);
            if (builder.Length > 0 && podfile[podfile.Length - 1] != '\n')
                builder.Append('\n');
            builder.Append('\n');
            builder.Append("post_install do |installer|\n");
            builder.Append(Body("installer", minimum, "  "));
            builder.Append("end\n");
            return builder.ToString();
        }

        static string Body(string installer, string minimum, string indent)
        {
            var b = new StringBuilder();
            b.Append(indent).Append(Marker).Append('\n');
            b.Append(indent).Append(installer).Append(".pods_project.targets.each do |logisticore_target|\n");
            b.Append(indent).Append("  logisticore_target.build_configurations.each do |logisticore_config|\n");
            b.Append(indent).Append("    logisticore_current = logisticore_config.build_settings['IPHONEOS_DEPLOYMENT_TARGET']\n");
            b.Append(indent).Append("    if logisticore_current && Gem::Version.new(logisticore_current) < Gem::Version.new('").Append(minimum).Append("')\n");
            b.Append(indent).Append("      logisticore_config.build_settings['IPHONEOS_DEPLOYMENT_TARGET'] = '").Append(minimum).Append("'\n");
            b.Append(indent).Append("    end\n");
            b.Append(indent).Append("  end\n");
            b.Append(indent).Append("end\n");
            return b.ToString();
        }
    }
}
