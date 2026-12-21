using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Empty additive scenes for edit mode tests. Unity 6.3 refuses an additive
    /// <see cref="EditorSceneManager.NewScene(NewSceneSetup, NewSceneMode)"/> while any untitled scene is open,
    /// and the Test Runner starts every edit mode run in an untitled scene. Each open untitled scene is
    /// first saved under <c>Temp/</c> (outside Assets: never imported, no .meta, cleared when the Editor quits).
    /// </summary>
    static class TestScenes
    {
        const string Folder = "Temp/LogistiCoreTestScenes";
        static int _next;

        internal static Scene NewAdditive()
        {
            Directory.CreateDirectory(Folder);
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var open = SceneManager.GetSceneAt(i);
                if (open.IsValid() && open.isLoaded && string.IsNullOrEmpty(open.path))
                    EditorSceneManager.SaveScene(open, Folder + "/Scene" + _next++ + ".unity");
            }

            return EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        }

        /// <summary>
        /// Closes a scene a test opened, even when it is the last one loaded. Unity never closes the last scene (an
        /// additive open can replace the runner's empty untitled scene), so an empty scene is added first; otherwise
        /// the closed-over scene stays loaded and active for every later fixture (ShellTopBarTests expects the map
        /// not to be the active scene).
        /// </summary>
        internal static void Close(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                return;
            if (SceneManager.sceneCount == 1)
                NewAdditive();
            EditorSceneManager.CloseScene(scene, true);
        }

        /// <summary>Closes the scene at <paramref name="path"/> when an earlier test left it loaded (see <see cref="Close"/>).</summary>
        internal static void CloseLeftover(string path)
        {
            Close(SceneManager.GetSceneByPath(path));
        }
    }
}
