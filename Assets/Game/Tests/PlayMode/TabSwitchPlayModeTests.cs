using System.Collections;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Tab switch speed, step 1 (17 Dec), on the real screens: a tab that loads another screen lights up and
    /// veils the old screen in the tapped frame and loads on the next; Jobs and Fleet open with no veil.
    /// </summary>
    public sealed class TabSwitchPlayModeTests
    {
        [UnityTest]
        public IEnumerator SceneTab_AnswersInTheTappedFrame_ThenLoadsTheScreen()
        {
            yield return SceneManager.LoadSceneAsync(AppNavigation.MapSceneName, LoadSceneMode.Single);
            yield return null;
            yield return null;
            var bar = FindInActiveScene<AppTabBar>();
            Assert.IsNotNull(bar);
            Assert.AreEqual(AppTab.WorldMap, bar.Active);
            Assert.IsFalse(bar.VeilShown);

            bar.TabButton(AppTab.Facility).onClick.Invoke();

            // The tapped frame: the answer is there and the map is still the screen.
            Assert.AreEqual(AppTab.Facility, bar.Active);
            Assert.IsTrue(bar.Cell(AppTab.Facility).enabled, "the tapped tab is lit in the tapped frame");
            Assert.IsFalse(bar.Cell(AppTab.WorldMap).enabled);
            Assert.IsTrue(bar.VeilShown, "the veil covers the map in the tapped frame");
            Assert.AreEqual(AppNavigation.MapSceneName, SceneManager.GetActiveScene().name);

            // A second tap on the way out changes nothing.
            bar.TabButton(AppTab.Company).onClick.Invoke();
            Assert.AreEqual(AppTab.Facility, bar.Leaving);

            for (var i = 0; i < 6 && SceneManager.GetActiveScene().name != AppNavigation.FacilitySceneName; i++)
                yield return null;
            Assert.AreEqual(AppNavigation.FacilitySceneName, SceneManager.GetActiveScene().name, "the Facility loaded, not the Company");
            yield return null;
            yield return null;

            var next = FindInActiveScene<AppTabBar>();
            Assert.IsNotNull(next);
            Assert.AreNotSame(bar, next);
            Assert.AreEqual(AppTab.Facility, next.Active);
            Assert.AreEqual(AppTab.None, next.Leaving);
            Assert.IsFalse(next.VeilShown, "the new screen starts without the veil");

            next.TabButton(AppTab.WorldMap).onClick.Invoke();
            Assert.AreEqual(AppTab.WorldMap, next.Active);
            Assert.IsTrue(next.VeilShown);
            for (var i = 0; i < 6 && SceneManager.GetActiveScene().name != AppNavigation.MapSceneName; i++)
                yield return null;
            Assert.AreEqual(AppNavigation.MapSceneName, SceneManager.GetActiveScene().name);
        }

        [UnityTest]
        public IEnumerator JobsAndFleetTabs_OpenWithoutAVeil()
        {
            yield return SceneManager.LoadSceneAsync(AppNavigation.MapSceneName, LoadSceneMode.Single);
            yield return null;
            yield return null;
            var shell = MapCommandShell.Find(SceneManager.GetActiveScene());
            var bar = FindInActiveScene<AppTabBar>();
            Assert.IsNotNull(shell);
            Assert.IsNotNull(bar);
            var panel = shell.Management;
            Assert.IsNotNull(panel);

            bar.TabButton(AppTab.Contracts).onClick.Invoke();

            Assert.IsNull(bar.Veil, "a tab that stays on the map shows no veil");
            Assert.AreEqual(AppTab.None, bar.Leaving);
            Assert.IsTrue(shell.ManagementOpen);
            Assert.AreEqual(MapModule.Jobs, shell.ActiveModule);
            Assert.IsTrue(panel.Jobs.gameObject.activeInHierarchy, "the Jobs screen is there in the tapped frame");
            yield return null;
            Assert.AreEqual(AppTab.Contracts, bar.Active);
            Assert.IsTrue(bar.Cell(AppTab.Contracts).enabled);
            Assert.Greater(panel.PanelRect.rect.width, 1f);
            Assert.Greater(panel.PanelRect.rect.height, 1f);

            bar.TabButton(AppTab.Fleet).onClick.Invoke();

            Assert.IsNull(bar.Veil);
            Assert.AreEqual(MapModule.Fleet, shell.ActiveModule);
            Assert.IsTrue(panel.Fleet.gameObject.activeInHierarchy, "the Fleet screen is there in the tapped frame");
            Assert.IsFalse(panel.Jobs.gameObject.activeSelf);

            bar.TabButton(AppTab.WorldMap).onClick.Invoke();
            Assert.IsFalse(shell.ManagementOpen);
            Assert.IsNull(bar.Veil);
        }

        static T FindInActiveScene<T>() where T : Component
        {
            var roots = SceneManager.GetActiveScene().GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var found = roots[i].GetComponentInChildren<T>(true);
                if (found != null)
                    return found;
            }

            return null;
        }
    }
}
