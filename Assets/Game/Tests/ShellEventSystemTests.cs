using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Every Play used to leave one DontSave EventSystem behind, so the second Play had two systems
    /// and UI buttons stopped responding. Play-mode systems must belong to the scene, and leftovers
    /// from earlier sessions must be cleared.
    /// </summary>
    public sealed class ShellEventSystemTests
    {
        [Test]
        public void Playing_CreatesSceneOwnedSystem_NotDontSave()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                var system = ShellEventSystem.Ensure(scene, true);
                Assert.IsNotNull(system);
                Assert.AreEqual(scene, system.gameObject.scene);
                Assert.AreNotEqual(HideFlags.DontSave, system.gameObject.hideFlags & HideFlags.DontSave);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void EditMode_StillMarksDontSave()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                var system = ShellEventSystem.Ensure(scene, false);
                Assert.AreEqual(HideFlags.DontSave, system.gameObject.hideFlags & HideFlags.DontSave);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void Playing_RemovesLeftoverSystemsFromEarlierSessions()
        {
            var old = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            GameObject leftover = null;
            try
            {
                leftover = new GameObject("EventSystem", typeof(EventSystem));
                SceneManager.MoveGameObjectToScene(leftover, old);
                leftover.hideFlags = HideFlags.DontSave;

                var system = ShellEventSystem.Ensure(scene, true);

                Assert.IsTrue(leftover == null, "the DontSave leftover must be destroyed");
                Assert.AreEqual(1, CountIn(scene));
                Assert.AreEqual(scene, system.gameObject.scene);
            }
            finally
            {
                if (leftover != null)
                    Object.DestroyImmediate(leftover);
                EditorSceneManager.CloseScene(scene, true);
                EditorSceneManager.CloseScene(old, true);
            }
        }

        [Test]
        public void Playing_KeepsSceneAuthoredSystemsElsewhere()
        {
            var other = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                var authored = new GameObject("EventSystem", typeof(EventSystem));
                SceneManager.MoveGameObjectToScene(authored, other);

                ShellEventSystem.Ensure(scene, true);

                Assert.IsTrue(authored != null, "a saved scene system is not a leftover");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                EditorSceneManager.CloseScene(other, true);
            }
        }

        [Test]
        public void Ensure_IsIdempotent()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                var first = ShellEventSystem.Ensure(scene, true);
                var second = ShellEventSystem.Ensure(scene, true);
                Assert.AreSame(first, second);
                Assert.AreEqual(1, CountIn(scene));
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        static int CountIn(Scene scene)
        {
            var count = 0;
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
                count += roots[i].GetComponentsInChildren<EventSystem>(true).Length;
            return count;
        }
    }
}
