using System;
using System.Reflection;
using LogistiCore.Map;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner's Unity at 1688604 (Reload Domain off): after one Play session a "MapRoutes" layer stayed behind with no
    /// scene. Its slots were empty (NREs at MapRouteLayer Tick and Sync, MapRoadEventLayer Sync) and it doubled the
    /// route layers in the next runs. A script reload keeps a MonoBehaviour's private fields but drops readonly arrays
    /// and static events, so a kept "built" or "listening" flag lies after it. A layer left in no loaded scene is
    /// swept, and it ignores events until then.
    /// </summary>
    public sealed class MapSceneOwnedTests
    {
        const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;

        /// <summary>
        /// The flags that stand for what a script reload drops (the static events, the readonly arrays a layer fills
        /// in Build) start over with it. Engine-free.
        /// </summary>
        [TestCase(typeof(MapSceneOwned), "_listening")]
        [TestCase(typeof(MapRouteLayer), "_listening")]
        [TestCase(typeof(MapRouteLayer), "_built")]
        [TestCase(typeof(MapRoadEventLayer), "_built")]
        [TestCase(typeof(MapRoutePreviewLayer), "_built")]
        public void ReloadFlags_AreNotKeptAcrossAScriptReload(Type type, string name)
        {
            var field = type.GetField(name, Instance);
            Assert.IsNotNull(field, type.Name + "." + name);
            Assert.AreEqual(typeof(bool), field.FieldType);
            Assert.IsTrue(field.IsNotSerialized, type.Name + "." + name + " must be [NonSerialized]");

            // The arrays Build fills are readonly (a reload gives fresh, empty ones), so the flag must start over too.
            if (name == "_built")
            {
                var arrays = 0;
                foreach (var other in type.GetFields(Instance))
                {
                    if (other.FieldType.IsArray && other.IsInitOnly)
                        arrays++;
                }

                Assert.Greater(arrays, 0, type.Name);
            }

            // The owned-object flag: the owning scene is kept (serialized), the listening flag is not.
            if (type == typeof(MapSceneOwned))
                Assert.IsNotNull(type.GetField("_ownerHandle", Instance).GetCustomAttribute<SerializeField>());
        }

        /// <summary>
        /// A rebuild after a reload (fresh arrays, flag reset) refills the slots and keeps one set of children: the
        /// ones made before the reload are cleared, another layer's children on the same root are kept.
        /// </summary>
        [Test]
        public void Rebuild_AfterAScriptReload_RefillsTheSlotsWithoutDuplicates()
        {
            var cameraObject = new GameObject("OwnedTestCamera", typeof(Camera));
            var root = new GameObject(MapRouteLayer.ObjectName);
            try
            {
                var camera = cameraObject.GetComponent<Camera>();
                camera.orthographic = true;
                var events = MapRoadEventLayer.Create(root, camera);
                var layer = MapRouteLayer.Create(root, camera);
                var children = root.transform.childCount;
                // A route's line, its truck's cab and trailer and their light; the events' pictures and their coloured roads.
                Assert.AreEqual(MapRouteLayer.MaxRoutes * 4 + EventIcons(events) + MapRoadEventStretch.Kinds, children);
                Assert.IsNotNull(layer.SlotMesh(0));

                // What a script reload leaves: empty readonly arrays and, with [NonSerialized], a reset flag.
                var slots = (Array)typeof(MapRouteLayer).GetField("_slots", Instance).GetValue(layer);
                Array.Clear(slots, 0, slots.Length);
                typeof(MapRouteLayer).GetField("_built", Instance).SetValue(layer, false);
                Assert.IsNull(layer.SlotMesh(0));

                // The next use rebuilds (no NRE in Sync), with one set of children and the event icons kept.
                Assert.DoesNotThrow(() => layer.Sync(MapDispatch.Road));
                Assert.IsNotNull(layer.SlotMesh(0));
                Assert.AreEqual(children, root.transform.childCount);
                for (var i = 0; i < root.transform.childCount; i++)
                    Assert.IsNotNull(root.transform.GetChild(i).gameObject);
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(cameraObject);
            }
        }

        /// <summary>
        /// A layer whose scene is gone (as leaving Play mode left the owner's "MapRoutes") is an orphan: it ignores
        /// events, and the editor's sweep ends it. A layer in a loaded scene is neither.
        /// </summary>
        [Test]
        public void Leftover_InNoScene_IgnoresEventsAndIsSwept()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var cameraObject = new GameObject("OwnedTestCamera", typeof(Camera));
            var item = new GameObject(MapRouteLayer.ObjectName);
            item.hideFlags = HideFlags.DontSave;
            SceneManager.MoveGameObjectToScene(item, scene);
            MapSceneOwned.Bind(item, scene);
            var layer = MapRouteLayer.Create(item, cameraObject.GetComponent<Camera>());
            try
            {
                Assert.IsFalse(MapSceneOwned.Orphaned(layer));
                MapSceneOwned.SweepLeftovers(false);
                Assert.IsTrue(item != null, "a layer in a loaded scene is kept");

                EditorSceneManager.CloseScene(scene, true);
                if (item != null)
                {
                    // The DontSave root outlived its scene, as the owner's did.
                    Assert.IsTrue(MapSceneOwned.Orphaned(layer));

                    // Its slots emptied as a reload empties them: an event must not reach Sync (the owner's NREs).
                    var slots = (Array)typeof(MapRouteLayer).GetField("_slots", Instance).GetValue(layer);
                    Array.Clear(slots, 0, slots.Length);
                    var handler = typeof(MapRouteLayer).GetMethod("OnDeliveriesApplied", Instance);
                    Assert.DoesNotThrow(() => handler.Invoke(layer, null));
                    Assert.IsFalse((bool)typeof(MapRouteLayer).GetField("_listening", Instance).GetValue(layer), "it stopped listening");

                    Assert.GreaterOrEqual(MapSceneOwned.SweepLeftovers(false), 1);
                }

                Assert.IsTrue(item == null, "no MapRoutes outlives its scene");
                Assert.IsTrue(MapSceneOwned.Orphaned(layer));
            }
            finally
            {
                if (item != null)
                    Object.DestroyImmediate(item);
                Object.DestroyImmediate(cameraObject);
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        static int EventIcons(MapRoadEventLayer layer)
        {
            var icons = (Array)typeof(MapRoadEventLayer).GetField("_icons", Instance).GetValue(layer);
            return icons.Length;
        }
    }
}
