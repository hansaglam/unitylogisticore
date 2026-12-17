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
    public sealed class MapOperationPlayModeTests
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
        public IEnumerator Footer_StaysUnconfiguredWithoutFakeOperations()
        {
            yield return SceneManager.LoadSceneAsync(AppNavigation.MapSceneName, LoadSceneMode.Single);
            yield return null;
            yield return null;
            MapOperationStrip.ClearOverride();
            var scene = SceneManager.GetActiveScene();
            var shell = MapCommandShell.Attach(scene);
            Assert.IsNotNull(shell);
            shell.Apply(Screen.width, Screen.height, Screen.safeArea);
            yield return null;
            Assert.IsFalse(MapOperationStrip.HasOverride);
            Assert.AreNotEqual(MapOperationStatus.Idle, shell.StripStatus);
            Assert.AreNotEqual(MapOperationStatus.SingleActive, shell.StripStatus);
            Assert.AreNotEqual(MapOperationStatus.MultipleActive, shell.StripStatus);
            Assert.IsFalse(shell.StripActionEnabled);
            Assert.IsFalse(MapOperationStrip.Current.Verified);
            Assert.IsFalse(MapOperationStrip.Current.TrustedRead);
            // Visual identity step 6 (owner, 17 December): while operations are unconfigured there is no strip and
            // no status chip anywhere, in the editor and development builds too; it says nothing rather than a note.
            Assert.AreEqual(string.Empty, shell.SummaryText, "no strip text while operations are unconfigured");
            Assert.IsFalse(shell.TryStatusScreenRect(Screen.width, Screen.height, out _), "no status chip while operations are unconfigured");
            Assert.AreEqual("Logisti", Find(shell.transform, "Brand").GetComponent<UnityEngine.UI.Text>().text);
            Assert.AreEqual(1, Count<EventSystem>(scene));
            Assert.AreEqual(1, Count<MapCommandShell>(scene));
            shell.OpenJobsFromStrip();
            Assert.IsFalse(shell.ManagementOpen);
        }

        static Transform Find(Transform root, string name)
        {
            if (root.name == name)
                return root;
            for (var i = 0; i < root.childCount; i++)
            {
                var found = Find(root.GetChild(i), name);
                if (found != null)
                    return found;
            }

            return null;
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
