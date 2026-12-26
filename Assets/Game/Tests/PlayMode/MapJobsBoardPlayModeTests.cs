using System;
using System.Collections;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Facility;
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
    /// The Jobs screen that starts from the trucks, in the running map scene: every button is the topmost hit at its
    /// centre and runs its handler, the pictures come in, and when a truck leaves its postcard flies to its card.
    /// </summary>
    public sealed class MapJobsBoardPlayModeTests
    {
        readonly List<RaycastResult> _hits = new List<RaycastResult>();
        DateTime _now;

        [SetUp]
        public void SetUp()
        {
            ClientJobsRuntime.HoldNoSessionForTests();
            MapCommandShell.HoldPosedScreenForTests = true;
            _now = DateTime.UtcNow;
            MapDispatchDemo.UseClockForTests(() => _now);
            MapJobsBoard.EffectsForTests = FacilityEffectsQuality.High;
        }

        [TearDown]
        public void TearDown()
        {
            MapJobsBoard.EffectsForTests = null;
            MapDispatchDemo.End();
            MapDispatchDemo.UseClockForTests(null);
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            MapRoutePreview.Clear();
            ClientJobsRuntime.ReleaseNoSessionForTests();
            MapCommandShell.HoldPosedScreenForTests = false;
        }

        [UnityTest]
        public IEnumerator EveryTapLands_AndThePostcardFliesToItsTruck()
        {
#if UNITY_EDITOR
            // The command line's window is 640×480, too narrow for the big screen; an open editor keeps its own size.
            if (Application.isBatchMode)
                UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1688, 780, "Phone");
#endif
            yield return SceneManager.LoadSceneAsync(AppNavigation.MapSceneName, LoadSceneMode.Single);
            yield return null;
            yield return null;
            MapJobsStore.ClearOverride();
            MapDispatch.ResetForTests();
            var shell = MapCommandShell.Attach(SceneManager.GetActiveScene());
            shell.Apply(Screen.width, Screen.height, new Rect(0f, 0f, Screen.width, Screen.height));
            shell.OpenManagement(MapModule.Jobs);
            MapDispatchDemo.Begin();
            shell.SetManagementExpanded(true);
            var jobs = shell.Management.Jobs;
            jobs.Refresh();
            yield return Settle(12);
            for (var wait = 0; wait < 120 && !shell.Management.Expanded; wait++)
                yield return null;
            yield return new WaitForSecondsRealtime(0.5f);
            if (Screen.width < Screen.height * 1.7f)
                Assert.Ignore("the Game view is not a phone's shape: " + Screen.width + "x" + Screen.height);
            Assert.IsTrue(jobs.BoardOpen);
            var board = jobs.Board;
            for (var i = 0; i < board.JobCardCount; i++)
                Assert.IsNotNull(board.JobPicture(i), "picture " + i);

            AssertTopmost(board.HistoryButton, "history");
            AssertTopmost(board.RouteButton(1), "road");
            AssertTopmost(board.DriverButton, "driver");
            AssertTopmost(board.OriginButton, "show origin");
            AssertTopmost(board.DestinationButton, "show destination");
            AssertTopmost(board.DepartButton, "send");
            Click(board.JobRect(1).GetComponent<Button>());
            Assert.AreEqual(board.JobsShown[1].ContractId, board.JobId);
            Click(board.RouteButton(1));
            Click(board.DriverButton);
            yield return Settle(2);
            Assert.IsTrue(board.DriversOpen);
            AssertTopmost(board.DriverChoices[1], "another driver");
            Click(board.DriverChoices[1]);
            yield return Settle(2);

            var truck = board.TruckId;
            var index = 0;
            for (var i = 0; i < board.Trucks.Count; i++)
                index = board.Trucks[i].Asset.AssetId == truck ? i : index;
            var from = Center((RectTransform)board.JobRect(1).transform);
            Click(board.DepartButton);
            Assert.AreEqual(1, MapDispatch.TrucksOnRoad);
            Assert.AreNotEqual(truck, board.TruckId, "the next free truck");
            Assert.IsTrue(board.Flying);
            Assert.Less(Vector2.Distance(from, Center(board.FlightRect)), 2f, "it starts where the postcard was");
            // A slow phone draws the desk anew for longer than the whole flight takes: the postcard still flies.
            System.Threading.Thread.Sleep(700);
            var last = from;
            for (var i = 0; i < 600 && board.Flying; i++)
            {
                last = Center(board.FlightRect);
                yield return null;
            }

            Assert.IsFalse(board.Flying);
            var card = board.TruckRect(index);
            Assert.IsTrue(RectTransformUtility.RectangleContainsScreenPoint(card, last, null) || Vector2.Distance(last, Center(card)) < card.rect.width * card.lossyScale.x,
                "and ends on its truck");
            yield return Settle(40);

            // The countdown on the card runs by itself.
            var before = board.TruckStateText(index);
            _now = _now.AddMinutes(1.9);
            ClientServerClock.DeviceUtc = () => _now;
            yield return new WaitForSecondsRealtime(0.6f);
            ClientServerClock.ResetForTests();
            Assert.AreNotEqual(before, board.TruckStateText(index));

            // The map buttons fold the screen, as they always did.
            Click(board.OriginButton);
            yield return Settle(4);
            Assert.IsFalse(shell.Management.Expanded, "the panel folded to show the map");
        }

        static IEnumerator Settle(int frames)
        {
            for (var i = 0; i < frames; i++)
                yield return null;
            Canvas.ForceUpdateCanvases();
        }

        static Vector2 Center(RectTransform rect)
        {
            return rect.TransformPoint(rect.rect.center);
        }

        void AssertTopmost(Button button, string what)
        {
            var data = new PointerEventData(EventSystem.current) { position = Center((RectTransform)button.transform) };
            _hits.Clear();
            EventSystem.current.RaycastAll(data, _hits);
            Assert.Greater(_hits.Count, 0, what);
            Assert.AreSame(button.gameObject, ExecuteEvents.GetEventHandler<IPointerClickHandler>(_hits[0].gameObject), what + " under " + _hits[0].gameObject.name);
        }

        static void Click(Button button)
        {
            Assert.IsTrue(button.IsInteractable(), button.name);
            ExecuteEvents.Execute(button.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
        }
    }
}
