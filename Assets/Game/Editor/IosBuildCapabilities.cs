using UnityEditor;
using UnityEditor.Callbacks;
#if UNITY_IOS
using UnityEditor.iOS.Xcode;
#endif

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// iOS capabilities the game's code needs, written into the generated Xcode project after every iOS build:
    /// Sign in with Apple (G4, our AuthenticationServices bridge). Nothing else is changed; signing stays in Xcode.
    /// The entitlements file sits next to the project's other files and is regenerated with each build.
    /// </summary>
    public static class IosBuildCapabilities
    {
        /// <summary>The entitlements file, relative to the Xcode project's folder.</summary>
        public const string EntitlementsPath = "Unity-iPhone/LogistiCore.entitlements";

        [PostProcessBuild(100)]
        public static void OnPostprocessBuild(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS)
                return;
#if UNITY_IOS
            var projectPath = PBXProject.GetPBXProjectPath(path);
            var project = new PBXProject();
            project.ReadFromFile(projectPath);
            var main = project.GetUnityMainTargetGuid();
            var capabilities = new ProjectCapabilityManager(projectPath, EntitlementsPath, null, main);
            capabilities.AddSignInWithApple();
            capabilities.WriteToFile();
#endif
        }
    }
}
