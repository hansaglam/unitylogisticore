using System.Collections;
using LogistiCore.Backend;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LogistiCore.Tests
{
    public sealed class MapFleetPlayModeTests
    {
        /// <summary>
        /// Starts without a session on any machine: the backend is held Unconfigured/offline for the test, whatever
        /// this editor's LocalClientEnvironment or emulator sign-in is, and the real state comes back afterwards.
        /// </summary>
        [SetUp]
        public void HoldNoSession()
        {
            ClientJobsRuntime.HoldNoSessionForTests();
        }

        [TearDown]
        public void ReleaseNoSession()
        {
            ClientJobsRuntime.ReleaseNoSessionForTests();
        }

        [UnityTest]
        public IEnumerator Fleet_ShowsTheDemoWithoutTouchingTheStore()
        {
            yield return SceneManager.LoadSceneAsync(AppNavigation.MapSceneName, LoadSceneMode.Single);
            yield return null;
            yield return null;
            MapFleetStore.ClearOverride();
            Assert.IsTrue(FirebaseClient.HeldOfflineForTests, "the test runs without a session");
            Assert.IsFalse(ClientJobsRuntime.LiveAttached);
            var scene = SceneManager.GetActiveScene();
            var shell = MapCommandShell.Attach(scene);
            Assert.IsNotNull(shell);
            shell.Apply(Screen.width, Screen.height, Screen.safeArea);
            shell.OpenManagement(MapModule.Fleet);
            yield return null;
            Assert.IsFalse(MapFleetStore.HasOverride);
            Assert.AreNotEqual(MapFleetStatus.Ready, shell.Management.Fleet.Status);
            Assert.AreNotEqual(MapFleetStatus.Empty, shell.Management.Fleet.Status);
            // Without a session the screen shows the marked demo fleet; the store gets none of it.
            Assert.IsTrue(shell.Management.Fleet.IsDemo);
            Assert.AreEqual(4, shell.Management.Fleet.ActiveRowCount, "the Trucks tab lists the demo's four trucks");
            Assert.AreEqual(MapFleetStatus.Unconfigured, MapFleetStore.Current.Status);
            Assert.AreEqual(1, Count<EventSystem>(scene));
            Assert.AreEqual(1, Count<MapManagementPanel>(scene));
        }

        static int Count<T>(Scene scene) where T : Component
        {
            var count = 0;
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
                count += roots[i].GetComponentsInChildren<T>(true).Length;
            return count;
        }
    }
}
