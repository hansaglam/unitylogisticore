using System;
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
    /// <para>
    /// Leaving Play mode (owner's Unity at 1688604, Reload Domain off): a "MapRoutes" layer stayed behind with no
    /// scene. Two holes let it through. (1) A script reload keeps a MonoBehaviour's private fields (Unity's hot-reload
    /// serialization) but drops every static event, so the old <c>_listening</c> stayed true and <see cref="Listen"/>
    /// never subscribed again: the layer no longer heard its scene unload or the app quit. It is
    /// <see cref="NonSerializedAttribute"/> now. (2) Ending on quit used the deferred <c>Destroy</c>, which leaving
    /// Play mode need not run any more; it is immediate now. As the last guard, the editor sweeps every owned
    /// object when it is back in Edit mode and every orphan (no loaded scene) after a script reload
    /// (<see cref="SweepLeftovers"/>), and a layer that finds itself orphaned ignores events (<see cref="Orphaned"/>).
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapSceneOwned : MonoBehaviour
    {
        // The owning scene's handle; serialized so a script reload in Play mode keeps it.
        [SerializeField] int _ownerHandle;

        // Not kept across a script reload: the static events it stands for are not either.
        [NonSerialized] bool _listening;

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

        internal bool Listening => _listening;

        /// <summary>
        /// True when <paramref name="layer"/> is gone or lives in no loaded scene: a leftover of an earlier Play
        /// session or of an unloaded scene. Such a layer must not act on events (it ends instead, see
        /// <see cref="SweepLeftovers"/>).
        /// </summary>
        public static bool Orphaned(Component layer)
        {
            if (layer == null)
                return true;
            var scene = layer.gameObject.scene;
            return !scene.IsValid() || !scene.isLoaded;
        }

        /// <summary>
        /// Destroys the owned objects left behind: every one when <paramref name="all"/> (the editor is back in Edit
        /// mode, so all of them belonged to the Play session), otherwise those in no loaded scene. Returns how many.
        /// </summary>
        internal static int SweepLeftovers(bool all)
        {
            var found = Resources.FindObjectsOfTypeAll<MapSceneOwned>();
            var count = 0;
            for (var i = 0; i < found.Length; i++)
            {
                var owned = found[i];
                if (owned == null || IsAsset(owned))
                    continue;
                if (!all && !Orphaned(owned))
                    continue;
                owned.Stop();
                DestroyImmediate(owned.gameObject);
                count++;
            }

            return count;
        }

        /// <summary>
        /// Destroys the children of <paramref name="root"/> a layer made (<see cref="HideFlags.DontSave"/>, named
        /// <paramref name="first"/> or <paramref name="second"/> and a number), with their meshes and materials. A
        /// layer calls it before it builds: after a script reload its arrays are empty again, but the children it made
        /// before are still there. Other children (another layer's on the same root) are kept.
        /// </summary>
        internal static void ClearChildren(Transform root, string first, string second = null)
        {
            if (root == null)
                return;
            for (var c = root.childCount - 1; c >= 0; c--)
            {
                var child = root.GetChild(c).gameObject;
                if (child.hideFlags != HideFlags.DontSave || !(Numbered(child.name, first) || Numbered(child.name, second)))
                    continue;
                var filter = child.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null && filter.sharedMesh.hideFlags == HideFlags.DontSave)
                    DestroyImmediate(filter.sharedMesh);
                var renderer = child.GetComponent<Renderer>();
                if (renderer != null && renderer.sharedMaterial != null && renderer.sharedMaterial.hideFlags == HideFlags.DontSave)
                    DestroyImmediate(renderer.sharedMaterial);
                DestroyImmediate(child);
            }
        }

        static bool Numbered(string name, string prefix)
        {
            if (string.IsNullOrEmpty(prefix) || name.Length <= prefix.Length || !name.StartsWith(prefix, StringComparison.Ordinal))
                return false;
            for (var i = prefix.Length; i < name.Length; i++)
            {
                if (name[i] < '0' || name[i] > '9')
                    return false;
            }

            return true;
        }

        static bool IsAsset(UnityEngine.Object item)
        {
#if UNITY_EDITOR
            return UnityEditor.EditorUtility.IsPersistent(item);
#else
            return false;
#endif
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        static void InstallEditorSweep()
        {
            UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeChanged;

            // After a script reload in Edit mode, leftovers in no scene would otherwise live on (the owner's case).
            if (!UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
                UnityEditor.EditorApplication.delayCall += SweepOrphans;
        }

        static void SweepOrphans()
        {
            if (!UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
                SweepLeftovers(false);
        }

        static void OnPlayModeChanged(UnityEditor.PlayModeStateChange change)
        {
            if (change == UnityEditor.PlayModeStateChange.EnteredEditMode)
                SweepLeftovers(true);
        }
#endif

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
            // Leaving Play mode in the editor: a deferred Destroy need not run any more, so end it now.
            if (this != null)
                End(true);
        }

        void End(bool now = false)
        {
            Stop();
            if (Application.isPlaying && !now)
                Destroy(gameObject);
            else
                DestroyImmediate(gameObject);
        }
    }
}
