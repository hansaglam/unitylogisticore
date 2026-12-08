using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace LogistiCore.UI
{
    /// <summary>
    /// The one EventSystem a shell scene needs. In play mode the system belongs to the scene and dies with it.
    /// It must not be DontSave there: Unity keeps DontSave objects across scene loads and, with domain
    /// reload disabled, across play sessions, so every Play used to add one more system and UI input stopped.
    /// Edit-mode builds (tests) still mark it DontSave so it is never written into the scene file.
    /// </summary>
    static class ShellEventSystem
    {
        internal const string ObjectName = "EventSystem";

        /// <summary>
        /// Returns the scene's system, creating it when missing. In play mode, DontSave systems left behind
        /// outside this scene are removed first.
        /// </summary>
        internal static EventSystem Ensure(Scene scene, bool playing)
        {
            if (!scene.IsValid())
                return null;

            if (playing)
                RemoveStray(scene);

            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var existing = roots[i].GetComponentInChildren<EventSystem>(true);
                if (existing != null)
                    return existing;
            }

            var eventObject = new GameObject(ObjectName, typeof(EventSystem), typeof(InputSystemUIInputModule));
            if (!playing)
                ShellWidgets.Mark(eventObject);
            if (eventObject.scene != scene)
                SceneManager.MoveGameObjectToScene(eventObject, scene);
            return eventObject.GetComponent<EventSystem>();
        }

        /// <summary>
        /// Removes DontSave systems that are not part of the given scene. Scene-authored systems
        /// (the map scene has one) are never DontSave and are left alone.
        /// </summary>
        internal static int RemoveStray(Scene keep)
        {
            var removed = 0;
            var systems = Resources.FindObjectsOfTypeAll<EventSystem>();
            for (var i = 0; i < systems.Length; i++)
            {
                var system = systems[i];
                if (system == null)
                    continue;

                var item = system.gameObject;
                if ((item.hideFlags & HideFlags.DontSave) != HideFlags.DontSave)
                    continue;
                if (item.scene == keep)
                    continue;
                // Prefabs and other assets are never DontSave scene objects, but stay safe.
                if (!item.scene.IsValid() && item.transform.parent == null && IsAsset(item))
                    continue;

                item.SetActive(false);
                if (Application.isPlaying)
                    Object.Destroy(item);
                else
                    Object.DestroyImmediate(item);
                removed++;
            }

            return removed;
        }

        static bool IsAsset(GameObject item)
        {
#if UNITY_EDITOR
            return UnityEditor.EditorUtility.IsPersistent(item);
#else
            return false;
#endif
        }
    }
}
