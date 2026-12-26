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

        [SetUp]
        public void SetUp()
        {
            // The list and the detail, as they stay for the past jobs and until the fleet has been read (26 Dec).
            MapJobsView.BoardOff = true;
        }

        [TearDown]
        public void TearDown()
        {
            MapJobsView.BoardOff = false;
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

            // A player taps what is on screen: the panel and the Contracts tab have finished fading in.
            yield return WaitForOpenTransition(shell);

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

            // Owner decision (13 Dec, "kabul → yola çık"; it replaces fb3 a): the demo truck and driver were picked, so
            // the accept went straight to the depart step and scrolled the detail to it: the summary, its "Change"
            // and Depart take the tap. Owner decision (fb6 1): the step tabs stayed at its top and still take the tap.
            Assert.IsTrue(card.StepCurrent(2), "the depart step is current after the accept");
            Assert.IsTrue(card.CrewVisible, "the depart step shows the picked truck and driver");
            for (var i = 0; i < 3; i++)
                AssertTopmost(card.StepButton(i), "step " + i + " after the accept");
            // The test window (640×480) is lower than a phone in points: the summary may start under the fold.
            yield return BringIntoView(jobs, card.CrewChangeButton);
            AssertTopmost(card.CrewChangeButton, "change truck & driver");
            AssertTopmost(card.DepartButton, "depart after the accept");

            // Change: back to the truck & driver step, the picker in view; nothing is sent.
            var intent = MapDispatchDemo.LastIntent;
            Click(card.CrewChangeButton);
            yield return Settle();
            Assert.IsTrue(card.StepCurrent(1), "Change went back to the truck & driver step");
            Assert.IsFalse(card.CrewVisible);
            Assert.AreEqual(intent, MapDispatchDemo.LastIntent, "Change sends nothing");
            yield return BringIntoView(jobs, jobs.EquipmentSelectButton(0));
            AssertTopmost(jobs.EquipmentSelectButton(0), "equipment select 0 after Change");

            // Truck & driver: the tab brings the picker into view and its buttons take taps.
            Click(card.StepButton(1));
            yield return Settle();
            var select = jobs.EquipmentSelectButton(0);
            Assert.IsNotNull(select);
            Assert.IsTrue(select.gameObject.activeInHierarchy, "the truck/driver picker shows after accepting");
            yield return BringIntoView(jobs, select);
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

        /// <summary>
        /// Waits (at most two seconds) until every fade under the management panel has finished: the panel and its
        /// tabs fade in from alpha 0 (<see cref="UiPanelFade"/>), and graphics drawn at alpha 0 are not drawn, so
        /// they take no raycasts while the dim blocker beside them (not faded) does.
        /// </summary>
        static IEnumerator WaitForOpenTransition(MapCommandShell shell)
        {
            var start = Time.realtimeSinceStartup;
            while (Fading(shell) && Time.realtimeSinceStartup - start < 2f)
                yield return null;
            Assert.IsFalse(Fading(shell), "the management panel finished opening");
            yield return Settle();
        }

        static bool Fading(MapCommandShell shell)
        {
            var fades = shell.Management.GetComponentsInChildren<UiPanelFade>(false);
            for (var i = 0; i < fades.Length; i++)
            {
                if (fades[i].Running || fades[i].Alpha < 1f)
                    return true;
            }

            return false;
        }

        /// <summary>Scrolls the detail, as a player's drag does, until the button's centre is in the middle of its viewport.</summary>
        static IEnumerator BringIntoView(MapJobsView jobs, Button button)
        {
            var viewport = jobs.DetailViewport;
            var content = jobs.DetailContent;
            var offset = viewport.InverseTransformPoint(((RectTransform)button.transform).TransformPoint(((RectTransform)button.transform).rect.center)).y - viewport.rect.center.y;
            var room = Mathf.Max(0f, content.rect.height - viewport.rect.height);
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Clamp(content.anchoredPosition.y - offset, 0f, room));
            yield return Settle();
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
            var centre = Centre(button);
            var top = TopHit(centre, what);
            Assert.IsTrue(
                top.transform == button.transform || top.transform.IsChildOf(button.transform),
                what + ": the tap lands on " + Path(top.transform) + ", not on the button. " + Geometry(button, centre));
        }

        /// <summary>Where the button, its panel and its scroll viewport are on screen, and every hit under the tap.</summary>
        string Geometry(Button button, Vector2 centre)
        {
            var text = new System.Text.StringBuilder();
            text.Append("tap ").Append(centre).Append(", button ").Append(ScreenRect(button.transform));
            var panel = button.GetComponentInParent<MapManagementPanel>();
            if (panel != null)
                text.Append(", panel frame ").Append(panel.PlacedScreenFrame);
            var mask = button.GetComponentInParent<RectMask2D>();
            if (mask != null)
                text.Append(", viewport ").Append(ScreenRect(mask.transform));
            var groups = button.GetComponentsInParent<CanvasGroup>();
            for (var i = 0; i < groups.Length; i++)
                text.Append(", alpha ").Append(groups[i].name).Append('=').Append(groups[i].alpha.ToString("0.00"));
            text.Append(", hits:");
            for (var i = 0; i < _hits.Count; i++)
                text.Append(' ').Append(_hits[i].gameObject.name).Append('(').Append(_hits[i].depth).Append(')');
            return text.ToString();
        }

        static Rect ScreenRect(Transform node)
        {
            var rect = (RectTransform)node;
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var min = RectTransformUtility.WorldToScreenPoint(null, corners[0]);
            var max = RectTransformUtility.WorldToScreenPoint(null, corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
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
            Assert.AreEqual(
                button.gameObject,
                handler,
                button.name + ": the click goes to " + (handler != null ? handler.name : "nothing")
                    + " (top hit " + Path(top.transform) + ", detail scrolled to " + DetailScrollY(button) + "). " + Geometry(button, screen));
            ExecuteEvents.Execute(handler, data, ExecuteEvents.pointerClickHandler);
        }

        static Vector2 Centre(Button button)
        {
            var rect = (RectTransform)button.transform;
            var canvas = button.GetComponentInParent<Canvas>().rootCanvas;
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            return RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
        }

        /// <summary>How far the job detail is scrolled (content y), or "-" outside it: a step tab sits in the scrolled detail.</summary>
        static string DetailScrollY(Button button)
        {
            var view = button.GetComponentInParent<MapJobsView>();
            return view != null ? view.DetailScrollY.ToString("0") : "-";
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
