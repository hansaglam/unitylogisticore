using System;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner feedback fb8 1, one tap to the job: a job tapped in the city panel or in the compact Contracts list opens
    /// the big job screen on it at once (route, truck &amp; driver, depart); back or close returns to where the player
    /// was (the city panel, or the compact list) and the camera does not move. Posed at three screens.
    /// </summary>
    public sealed class MapOneTapJobTests
    {
        static readonly Vector2[] Screens =
        {
            new Vector2(2532f, 1170f),
            new Vector2(1920f, 1080f),
            new Vector2(844f, 390f)
        };

        static readonly Rect[] Safes =
        {
            new Rect(141f, 63f, 2250f, 1107f),
            new Rect(0f, 0f, 1920f, 1080f),
            new Rect(47f, 21f, 750f, 369f)
        };

        Func<string, string> _resolve;

        [SetUp]
        public void SetUp()
        {
            ClientJobsRuntime.HoldNoSessionForTests();
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            _resolve = MapDispatchCard.Resolve;
            MapDispatchCard.Resolve = key => key;
        }

        [TearDown]
        public void TearDown()
        {
            MapDispatchDemo.End();
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            MapRoutePreview.Clear();
            MapRoadEventsStore.ClearDemo();
            MapDispatchCard.Resolve = _resolve;
            AppNavigation.BlockSceneLoad = false;
            AppNavigation.SceneAvailableOverride = null;
            AppNavigation.ClearMapRequest();
            ClientJobsRuntime.ReleaseNoSessionForTests();
        }

        [Test]
        [JobsListScreen]
        public void CityJob_OpensTheBigScreenAndBackReturnsToTheCityWithTheCameraStill()
        {
            MapSceneSetup.EnsureLocalization();
            var scene = EditorSceneManager.OpenScene(AppNavigation.MapScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                AppNavigation.BlockSceneLoad = true;
                AppNavigation.SceneAvailableOverride = _ => false;
                var camera = FindCamera(scene);
                for (var s = 0; s < Screens.Length; s++)
                {
                    var label = Screens[s].x + "x" + Screens[s].y;
                    MapDispatch.ResetForTests();
                    shell.CloseContext();
                    shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                    MapDispatchDemo.Begin();
                    shell.ShowCity("tr-06-ankara");
                    var panel = shell.CityPanel;
                    Assert.Greater(panel.OfferRowCount, 0, label);
                    var pose = Pose(camera);

                    // Step 5 (16 Dec): a tap selects the job and draws its route; "Go to job" opens the big screen,
                    // on that job, at its route step.
                    SelectThenGo(shell, 0, label);
                    var jobs = shell.Management.Jobs;
                    Assert.IsTrue(shell.ManagementOpen, label);
                    Assert.IsTrue(shell.Management.Expanded, label + " the big screen, no compact step");
                    Assert.AreEqual(MapDispatchDemo.JobYalova, jobs.SelectedId, label);
                    Assert.IsTrue(jobs.DetailVisible, label + " the job's detail shows at once");
                    Assert.IsTrue(jobs.RouteCard.Visible, label + " route, truck & driver and depart");
                    Assert.AreEqual(MapCommandShell.JobReturn.City, shell.PendingJobReturn, label);
                    AssertPose(pose, camera, label + " opening");

                    // Back: the city panel again, the camera where it was.
                    jobs.BackFromDetail();
                    Assert.IsFalse(shell.ManagementOpen, label + " back closes the big screen");
                    Assert.AreEqual(MapCommandShell.PanelState.City, shell.State, label + " back to the city panel");
                    Assert.AreEqual("tr-06-ankara", shell.ShownCity, label);
                    Assert.AreEqual(MapCommandShell.JobReturn.None, shell.PendingJobReturn, label);
                    AssertPose(pose, camera, label + " back");

                    // Close (the detail's X) does the same.
                    SelectThenGo(shell, 0, label);
                    jobs.CloseFromDetail();
                    Assert.IsFalse(shell.ManagementOpen, label);
                    Assert.AreEqual(MapCommandShell.PanelState.City, shell.State, label + " close returns to the city panel too");

                    // The panel's own close button as well.
                    SelectThenGo(shell, 0, label);
                    shell.CloseManagementPanel();
                    Assert.AreEqual(MapCommandShell.PanelState.City, shell.State, label);
                    AssertPose(pose, camera, label + " panel close");

                    // Opened from the Contracts tab (not one tap), close still closes everything.
                    shell.OpenManagement(MapModule.Jobs);
                    shell.SetManagementExpanded(true);
                    Assert.AreEqual(MapCommandShell.JobReturn.None, shell.PendingJobReturn, label);
                    shell.CloseManagementPanel();
                    Assert.AreEqual(MapCommandShell.PanelState.Closed, shell.State, label);
                    MapDispatchDemo.End();
                }
            }
            finally
            {
                MapDispatchDemo.End();
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        [JobsListScreen]
        public void CompactListRow_OpensTheBigScreenAndBackReturnsToTheCompactList()
        {
            MapSceneSetup.EnsureLocalization();
            var scene = EditorSceneManager.OpenScene(AppNavigation.MapScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                AppNavigation.BlockSceneLoad = true;
                AppNavigation.SceneAvailableOverride = _ => false;
                var camera = FindCamera(scene);
                for (var s = 0; s < Screens.Length; s++)
                {
                    var label = Screens[s].x + "x" + Screens[s].y;
                    MapDispatch.ResetForTests();
                    shell.CloseContext();
                    shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                    MapDispatchDemo.Begin();
                    shell.OpenManagement(MapModule.Jobs);
                    Assert.IsFalse(shell.Management.Expanded, label + " the strip and rail open the compact list");
                    var jobs = shell.Management.Jobs;
                    var pose = Pose(camera);

                    Assert.IsTrue(jobs.TapRow(0), label);
                    Assert.IsTrue(shell.Management.Expanded, label + " one tap opens the big screen");
                    Assert.IsTrue(jobs.DetailVisible, label);
                    Assert.IsFalse(string.IsNullOrEmpty(jobs.SelectedId), label);
                    Assert.AreEqual(MapCommandShell.JobReturn.CompactList, shell.PendingJobReturn, label);
                    AssertPose(pose, camera, label + " opening");

                    jobs.BackFromDetail();
                    Assert.IsTrue(shell.ManagementOpen, label);
                    Assert.IsFalse(shell.Management.Expanded, label + " back to the compact list");
                    Assert.IsTrue(jobs.ListVisible, label);
                    AssertPose(pose, camera, label + " back");

                    // In the big list a row opens the job beside or over the list; back stays in the big screen.
                    shell.SetManagementExpanded(true);
                    Assert.IsTrue(jobs.TapRow(0), label);
                    Assert.IsTrue(jobs.DetailVisible, label);
                    Assert.AreEqual(MapCommandShell.JobReturn.None, shell.PendingJobReturn, label);
                    jobs.BackFromDetail();
                    Assert.IsTrue(shell.Management.Expanded, label);
                    shell.CloseContext();
                    MapDispatchDemo.End();
                }
            }
            finally
            {
                MapDispatchDemo.End();
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void ShowOriginStillFoldsAndEndsTheReturn()
        {
            MapSceneSetup.EnsureLocalization();
            var scene = EditorSceneManager.OpenScene(AppNavigation.MapScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                AppNavigation.BlockSceneLoad = true;
                AppNavigation.SceneAvailableOverride = _ => false;
                shell.CloseContext();
                shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
                MapDispatchDemo.Begin();
                shell.ShowCity("tr-06-ankara");
                SelectThenGo(shell, 0, "the demo's first job");
                var jobs = shell.Management.Jobs;
                Assert.AreEqual(MapCommandShell.JobReturn.City, shell.PendingJobReturn);
                // Edit mode has no running rig to move; the fold and the forgotten return are what is checked here
                // (the camera pan is MapJobDetailButtonsPlayModeTests').
                jobs.TryFocusDestination();
                Assert.AreEqual(MapCommandShell.JobReturn.None, shell.PendingJobReturn, "an explicit pan ends the return");
            }
            finally
            {
                MapDispatchDemo.End();
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        /// <summary>
        /// Step 5 (owner, 16 Dec; was "one tap opens the job"): a tap on a city card only selects it (cyan line) and
        /// draws its route, the city panel stays; the fixed "Go to job" button opens the selected job.
        /// </summary>
        internal static void SelectThenGo(MapCommandShell shell, int index, string label)
        {
            var panel = shell.CityPanel;
            Assert.IsTrue(panel.GoVisible, label + " the primary button is there with the cards");
            Assert.IsTrue(panel.TapOffer(index), label + " the card takes the tap");
            Assert.IsTrue(panel.OfferSelected(index), label + " a tap selects the card");
            Assert.AreEqual(index, panel.SelectedIndex, label + " one card is selected");
            Assert.AreEqual(panel.OfferId(index), MapRoutePreview.Key.Substring(MapRoutePreview.Key.Length - panel.OfferId(index).Length), label + " the selected job's route is on the map");
            Assert.IsFalse(shell.ManagementOpen, label + " a tap on a card opens nothing");
            Assert.AreEqual(MapCommandShell.PanelState.City, shell.State, label + " the city panel stays");
            Assert.IsTrue(panel.TapGo(), label + " \"Go to job\" opens the selected job");
        }

        static Camera FindCamera(UnityEngine.SceneManagement.Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var rig = root.GetComponentInChildren<MapCameraRig>(true);
                if (rig != null)
                    return rig.GetComponent<Camera>();
            }

            Assert.Fail("the map scene has a camera rig");
            return null;
        }

        static Vector4 Pose(Camera camera)
        {
            var p = camera.transform.position;
            return new Vector4(p.x, p.y, p.z, camera.orthographicSize);
        }

        static void AssertPose(Vector4 pose, Camera camera, string what)
        {
            var now = Pose(camera);
            Assert.AreEqual(pose.x, now.x, 1e-5f, what + ": camera x");
            Assert.AreEqual(pose.y, now.y, 1e-5f, what + ": camera y");
            Assert.AreEqual(pose.w, now.w, 1e-5f, what + ": zoom");
        }
    }
}
