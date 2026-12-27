using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Callbacks;
#if UNITY_IOS
using UnityEditor.iOS.Xcode;
#endif

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// The Xcode build step that sends the game's symbols to Firebase Crashlytics, so a crash report shows names instead of
    /// addresses. The package adds one itself that stops the whole build when GoogleService-Info.plist is not beside the
    /// Xcode project, and here it never is by default (the live values come from LocalClientEnvironment.asset). This one
    /// runs first and only warns; the package sees it and adds nothing. For a store build the owner puts the file
    /// beside the Xcode project (docs/release/canli-kurulum.md); it never enters the repo.
    /// </summary>
    public static class IosCrashSymbols
    {
        public const string PhaseName = "Crashlytics Run Script";

        /// <summary>"FirebaseCrashlytics/run" is what the package looks for before it adds its own.</summary>
        public const string Script =
            "PLIST=\"${PROJECT_DIR}/GoogleService-Info.plist\"\n" +
            "RUN=\"${PROJECT_DIR}/Pods/FirebaseCrashlytics/run\"\n" +
            "if [ ! -f \"$PLIST\" ]; then\n" +
            "  echo \"warning: GoogleService-Info.plist is not beside the Xcode project, so crash symbols are not sent.\"\n" +
            "  exit 0\n" +
            "fi\n" +
            "chmod u+x \"$RUN\" \"${PROJECT_DIR}/Pods/FirebaseCrashlytics/upload-symbols\"\n" +
            "\"$RUN\" -gsp \"$PLIST\"\n";

        /// <summary>What the step waits for: the finished program and its symbols.</summary>
        public static readonly string[] Inputs =
        {
            "$(TARGET_BUILD_DIR)/$(EXECUTABLE_PATH)",
            "${DWARF_DSYM_FOLDER_PATH}/${DWARF_DSYM_FILE_NAME}",
            "${DWARF_DSYM_FOLDER_PATH}/${DWARF_DSYM_FILE_NAME}/Contents/Info.plist",
            "${DWARF_DSYM_FOLDER_PATH}/${DWARF_DSYM_FILE_NAME}/Contents/Resources/DWARF/${PRODUCT_NAME}"
        };

        // Before the package's own step (100).
        [PostProcessBuild(99)]
        public static void OnPostprocessBuild(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS)
                return;
#if UNITY_IOS
            var projectPath = PBXProject.GetPBXProjectPath(path);
            var project = new PBXProject();
            project.ReadFromFile(projectPath);
            foreach (var guid in new[] { project.GetUnityMainTargetGuid(), project.GetUnityFrameworkTargetGuid() })
            {
                // A build over an existing Xcode project keeps the step it already has.
                if (project.GetShellScriptBuildPhaseForTarget(guid, PhaseName, "/bin/sh", Script) == null)
                    project.AddShellScriptBuildPhase(guid, PhaseName, "/bin/sh", Script, new List<string>(Inputs));
                project.SetBuildProperty(guid, "DEBUG_INFORMATION_FORMAT", "dwarf-with-dsym");
            }

            project.WriteToFile(projectPath);
#endif
        }
    }
}
