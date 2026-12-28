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
    /// Tab switch speed, steps 1 and 2 (17 Dec), on the real screens: a tab that loads another screen lights up
    /// and veils the old screen in the tapped frame and loads on the next; Jobs and Fleet open with no veil; and
    /// the screens that start closed (the map's four management screens, the Facility's staff screen and build
    /// tray) are made the first time they open, complete in that frame.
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

            // The Facility loads next to the map; until it is there the map stays up under the veil.
            for (var i = 0; i < 600 && SceneManager.GetActiveScene().name != AppNavigation.FacilitySceneName; i++)
            {
                Assert.IsTrue(bar.VeilShown, "the veil stays until the screen is there");
                Assert.AreEqual(AppTab.Facility, bar.Active);
                yield return null;
            }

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
            for (var i = 0; i < 600 && SceneManager.GetActiveScene().name != AppNavigation.MapSceneName; i++)
                yield return null;
            Assert.AreEqual(AppNavigation.MapSceneName, SceneManager.GetActiveScene().name);

            // The same map comes back, and its bar starts clean: no veil, its own tab.
            Assert.AreSame(bar, FindInActiveScene<AppTabBar>(), "the map was kept, not loaded again");
            Assert.IsTrue(bar.isActiveAndEnabled);
            Assert.AreEqual(AppTab.None, bar.Leaving);
            Assert.IsFalse(bar.VeilShown, "the map comes back without the veil");
            Assert.AreEqual(AppTab.WorldMap, bar.Active);
        }

        [UnityTest]
        public IEnumerator JobsAndFleetTabs_OpenWithoutAVeil_AndMakeTheirScreenInThatFrame()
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
            Assert.IsNull(panel.JobsIfMade, "no closed screen is made with the map");
            Assert.IsNull(panel.FleetIfMade);
            Assert.IsNull(panel.WarehousesIfMade);
            Assert.IsNull(panel.RoadIfMade);

            bar.TabButton(AppTab.Contracts).onClick.Invoke();

            Assert.IsNull(bar.Veil, "a tab that stays on the map shows no veil");
            Assert.AreEqual(AppTab.None, bar.Leaving);
            Assert.IsTrue(shell.ManagementOpen);
            Assert.AreEqual(MapModule.Jobs, shell.ActiveModule);
            var jobs = panel.JobsIfMade;
            Assert.IsNotNull(jobs, "the Jobs screen is made in the frame its tab is tapped");
            Assert.IsTrue(jobs.gameObject.activeInHierarchy);
            Assert.Greater(panel.CloseButton.transform.GetSiblingIndex(), jobs.transform.GetSiblingIndex(), "the panel's own buttons stay over a screen made late");
            Assert.IsNull(panel.FleetIfMade, "only the opened screen is made");
            Assert.IsNull(panel.WarehousesIfMade);
            Assert.IsNull(panel.RoadIfMade);
            yield return null;
            Assert.AreEqual(AppTab.Contracts, bar.Active);
            Assert.IsTrue(bar.Cell(AppTab.Contracts).enabled);
            Assert.Greater(panel.PanelRect.rect.width, 1f);
            Assert.Greater(panel.PanelRect.rect.height, 1f);

            bar.TabButton(AppTab.Fleet).onClick.Invoke();

            Assert.IsNull(bar.Veil);
            Assert.AreEqual(MapModule.Fleet, shell.ActiveModule);
            var fleet = panel.FleetIfMade;
            Assert.IsNotNull(fleet, "the Fleet screen is made in the frame its tab is tapped");
            Assert.IsTrue(fleet.gameObject.activeInHierarchy);
            Assert.IsFalse(jobs.gameObject.activeSelf, "the Jobs screen made earlier is kept, hidden");
            Assert.AreSame(jobs, panel.JobsIfMade);
            Assert.IsNull(panel.WarehousesIfMade);
            Assert.IsNull(panel.RoadIfMade);

            bar.TabButton(AppTab.WorldMap).onClick.Invoke();
            Assert.IsFalse(shell.ManagementOpen);
            Assert.IsNull(bar.Veil);
        }

        [UnityTest]
        public IEnumerator Facility_MakesTheStaffScreenAndTheBuildTray_WhenFirstOpened()
        {
            yield return SceneManager.LoadSceneAsync(AppNavigation.FacilitySceneName, LoadSceneMode.Single);
            yield return null;
            yield return null;
            yield return null;
            var shell = FindInActiveScene<FacilityShell>();
            Assert.IsNotNull(shell);
            var staff = shell.StaffPanel;
            var build = shell.BuildPanel;
            Assert.IsNotNull(staff);
            Assert.IsNotNull(build);
            Assert.IsFalse(staff.ScreenBuilt, "the closed staff screen is not made with the Facility");
            Assert.IsFalse(build.SurfacesBuilt, "nor the build tray, bar and confirm");
            Assert.IsTrue(staff.EntryVisible, "the Staff button is there from the first frame");
            Assert.IsTrue(build.EntryVisible, "and the Build button");

            Assert.IsTrue(staff.Open());
            Assert.IsTrue(staff.ScreenBuilt);
            Assert.IsTrue(staff.IsOpen);
            Assert.IsTrue(staff.PanelRect.gameObject.activeInHierarchy);
            Assert.Greater(staff.PanelRect.rect.width, 1f, "the screen is laid out in the frame it opens");
            Assert.Greater(staff.PanelRect.rect.height, 1f);
            Assert.Greater(staff.RoleCards, 0, "and already lists the roles");
            Assert.IsFalse(staff.EntryVisible);
            Assert.IsTrue(staff.Close());
            yield return null;
            Assert.IsTrue(staff.EntryVisible);

            Assert.IsTrue(build.OpenList());
            Assert.IsTrue(build.SurfacesBuilt);
            Assert.IsTrue(build.TrayVisible, "the tray shows in the frame it opens");
            Assert.AreEqual(FacilityBuildPanelMode.List, build.Mode);
            Assert.IsNotNull(build.TrayCloseButton);
            Assert.Greater(((RectTransform)build.TrayCloseButton.transform).rect.width, 1f, "laid out in that frame");
            var last = build.transform.GetChild(build.transform.childCount - 1);
            Assert.AreEqual(FacilityBuildPanel.MessageName, last.name, "the message strip stays over a tray made late");
            Assert.IsTrue(build.CloseList());
            yield return null;
            Assert.IsTrue(build.EntryVisible);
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
