using UnityEngine;
using UnityEngine.SceneManagement;

namespace LogistiCore.Map
{
    /// <summary>
    /// Ends a runtime root object together with the scene it was made for (owner test fb9). The map's own layers
    /// (routes, road network, road events, route preview) are scene roots with <see cref="HideFlags.DontSave"/> so they
    /// never land in the scene file; that flag also keeps them alive when the scene unloads, so every visit to another
    /// tab left four layers running. This destroys the object when its scene unloads, and when the app quits (in the
    /// editor that is leaving Play mode, which unloads no scene: the leftovers kept old event handlers alive).
    /// The handlers are taken in OnEnable, so a script reload during Play mode does not drop them, and are kept
    /// while the object is switched off: the map is hidden, not unloaded, behind Company and the Facility, and a
    /// hidden layer must still end with its scene.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapSceneOwned : MonoBehaviour
    {
        // The owning scene's handle; serialized so a script reload in Play mode keeps it.
        [SerializeField] int _ownerHandle;
        bool _listening;

        /// <summary>Ties <paramref name="item"/> to <paramref name="scene"/>: it is destroyed when that scene unloads.</summary>
        public static void Bind(GameObject item, Scene scene)
        {
            if (item == null || !scene.IsValid())
                return;
            var owned = item.GetComponent<MapSceneOwned>();
            if (owned == null)
                owned = item.AddComponent<MapSceneOwned>();
            owned.hideFlags = HideFlags.DontSave;
            owned._ownerHandle = scene.handle;
            if (owned.isActiveAndEnabled)
                owned.Listen();
        }

        internal int OwnerHandle => _ownerHandle;

        void OnEnable()
        {
            if (_ownerHandle == 0 && gameObject.scene.IsValid())
                _ownerHandle = gameObject.scene.handle;
            Listen();
        }

        void OnDestroy()
        {
            Stop();
        }

        void Listen()
        {
            if (_listening)
                return;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            Application.quitting += OnQuitting;
            _listening = true;
        }

        void Stop()
        {
            if (!_listening)
                return;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            Application.quitting -= OnQuitting;
            _listening = false;
        }

        void OnSceneUnloaded(Scene scene)
        {
            if (this == null || _ownerHandle == 0 || scene.handle != _ownerHandle)
                return;
            End();
        }

        void OnQuitting()
        {
            if (this != null)
                End();
        }

        void End()
        {
            Stop();
            if (Application.isPlaying)
                Destroy(gameObject);
            else
                DestroyImmediate(gameObject);
        }
    }
}
