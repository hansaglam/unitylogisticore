using System.Collections;
using System.Collections.Generic;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner's second Unity test (fb2): "Kalkışı göster", "Varışı göster", "Kabul Et" and the step tabs of the job
    /// card took no taps. In the real map scene, with the real EventSystem and GraphicRaycaster, every one of them
    /// must be the topmost raycast hit at its centre and a click there must run its handler.
    /// </summary>
    public sealed class MapJobDetailButtonsPlayModeTests
    {
        readonly List<RaycastResult> _hits = new List<RaycastResult>();

        [TearDown]
        public void TearDown()
        {
            MapDispatchDemo.End();
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            MapRoutePreview.Clear();
        }

        [UnityTest]
        public IEnumerator JobDetail_EveryButtonIsTheTopmostHitAndRunsItsHandler()
        {
            yield return SceneManager.LoadSceneAsync(AppNavigation.MapSceneName, LoadSceneMode.Single);
            yield return null;
            yield return null;
            MapJobsStore.ClearOverride();
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            var scene = SceneManager.GetActiveScene();
            var shell = MapCommandShell.Attach(scene);
            Assert.IsNotNull(shell);
            Assert.IsNotNull(EventSystem.current, "the map scene has an EventSystem");
            shell.Apply(Screen.width, Screen.height, Screen.safeArea);
            shell.OpenManagement(MapModule.Jobs);
            // The opt-in route demo plays the backend, so the whole offer → accept → equipment → depart card shows.
            MapDispatchDemo.Begin();
            shell.SetManagementExpanded(true);
            var jobs = shell.Management.Jobs;
            const string job = MapDispatchDemo.JobYalova;
            Assert.IsTrue(MapDispatch.Jobs.TryGet(job, out var item));
            MapDispatch.ChooseRoute(job, item.RouteOptions[0].RouteId);
            jobs.Select(job);
            yield return Settle();
            Assert.IsTrue(jobs.DetailVisible);
            var card = jobs.RouteCard;
            Assert.IsTrue(card.Visible);

            // Step tabs on an offer: they take the tap and say what opens later.
            jobs.OnStepTapped(0);
            yield return Settle();
            for (var i = 0; i < 3; i++)
                AssertTopmost(card.StepButton(i), "step " + i);
            Click(card.StepButton(1));
            Assert.AreEqual(OpsContent.RouteStepAssignLocked, MapDispatch.MessageFor(job));
            Click(card.StepButton(2));
            Assert.AreEqual(OpsContent.RouteStepDepartLocked, MapDispatch.MessageFor(job));

            // Accept (the demo answers locally; a live accept under the hold is covered in OwnerFeedback2Tests).
            yield return Settle();
            Assert.IsTrue(jobs.AcceptInteractable);
            AssertTopmost(jobs.AcceptButton, "accept");
            Click(jobs.AcceptButton);
            yield return Settle();
            Assert.IsTrue(MapDispatch.Jobs.TryGet(job, out item));
            Assert.AreEqual(MapJobContractStatus.Accepted, item.ContractStatus, "the accept handler ran");

            // Truck & driver: the tab brings the picker into view and its buttons take taps.
            Click(card.StepButton(1));
            yield return Settle();
            var select = jobs.EquipmentSelectButton(0);
            Assert.IsNotNull(select);
            Assert.IsTrue(select.gameObject.activeInHierarchy, "the truck/driver picker shows after accepting");
            AssertTopmost(select, "equipment select 0");
            // Forget the automatic pick: only the select handler sets it again before the next repaint.
            MapJobsEquipmentSelection.Clear();
            Click(select);
            Assert.AreEqual(job, MapJobsEquipmentSelection.ContractId, "the select handler ran");
            yield return Settle();

            // Depart: the tab brings the depart button into view.
            Click(card.StepButton(2));
            yield return Settle();
            Assert.IsTrue(card.DepartVisible);
            AssertTopmost(card.DepartButton, "depart");

            // Show origin / destination: the panel folds so the camera move is seen, and the camera moves.
            var rig = Object.FindAnyObjectByType<MapCameraRig>();
            Assert.IsNotNull(rig);
            AssertTopmost(jobs.OriginButton, "show origin");
            var before = rig.TargetCenter;
            Click(jobs.OriginButton);
            yield return Settle();
            Assert.IsTrue(MapCities.Same(item.OriginCityId, shell.ShownCity), shell.ShownCity);
            Assert.IsFalse(shell.Management.Expanded, "the expanded panel folded to show the map");
            Assert.Greater(Vector2.Distance(before, rig.TargetCenter), 0.01f, "the camera moved to the origin");

            shell.SetManagementExpanded(true);
            jobs.Select(job);
            yield return Settle();
            AssertTopmost(jobs.DestinationButton, "show destination");
            before = rig.TargetCenter;
            Click(jobs.DestinationButton);
            yield return Settle();
            Assert.IsTrue(MapCities.Same(item.DestinationCityId, shell.ShownCity), shell.ShownCity);
            Assert.Greater(Vector2.Distance(before, rig.TargetCenter), 0.01f, "the camera moved to the destination");
        }

        static IEnumerator Settle()
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>The topmost raycast hit at the button's centre is the button or a child of it.</summary>
        void AssertTopmost(Button button, string what)
        {
            Assert.IsNotNull(button, what);
            Assert.IsTrue(button.gameObject.activeInHierarchy, what + " is shown");
            Assert.IsTrue(button.IsInteractable(), what + " is interactable");
            var top = TopHit(Centre(button), what);
            Assert.IsTrue(
                top.transform == button.transform || top.transform.IsChildOf(button.transform),
                what + ": the tap lands on " + Path(top.transform) + ", not on the button");
        }

        GameObject TopHit(Vector2 screen, string what)
        {
            var data = new PointerEventData(EventSystem.current) { position = screen };
            _hits.Clear();
            EventSystem.current.RaycastAll(data, _hits);
            Assert.Greater(_hits.Count, 0, what + ": nothing under " + screen);
            return _hits[0].gameObject;
        }

        /// <summary>A tap the way the input module delivers it: the click goes to the hit's click handler.</summary>
        void Click(Button button)
        {
            var screen = Centre(button);
            var top = TopHit(screen, button.name);
            var data = new PointerEventData(EventSystem.current) { position = screen, button = PointerEventData.InputButton.Left };
            var handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(top);
            Assert.AreEqual(button.gameObject, handler, button.name + ": the click goes to " + (handler != null ? handler.name : "nothing"));
            ExecuteEvents.Execute(handler, data, ExecuteEvents.pointerClickHandler);
        }

        static Vector2 Centre(Button button)
        {
            var rect = (RectTransform)button.transform;
            var canvas = button.GetComponentInParent<Canvas>().rootCanvas;
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            return RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
        }

        static string Path(Transform node)
        {
            var path = node.name;
            for (var parent = node.parent; parent != null; parent = parent.parent)
                path = parent.name + "/" + path;
            return path;
        }
    }
}
