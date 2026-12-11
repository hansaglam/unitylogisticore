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
    }
}
