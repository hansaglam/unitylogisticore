using System;
using System.Collections;
using LogistiCore.Backend;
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
    /// Owner feedback fb8 in the running map scene (the screen is posed, not the Game view's: fb15, the shell holds the
    /// pose through <see cref="MapCommandShell.HoldPosedScreenForTests"/>, so a phone-sized Game view in the owner's
    /// editor no longer turns the 1920×1080 checks into phone ones), with the city panel of visual identity step 5
    /// (owner, 16 December; was "one tap opens the job"): a tap on a city's job card selects it and draws its route,
    /// and the fixed "Go to job" button
    /// opens the big job screen at once and its close and back return to the city panel with the camera exactly where
    /// it was (fb8 1); a tap on a truck travelling on the road opens its card (fb8 2). Clicks go to the buttons' own
    /// click handlers, as the input module delivers them.
    /// </summary>
    public sealed class MapOneTapJobPlayModeTests
    {
        const int Width = 1920;
        const int Height = 1080;
        DateTime _now;

        [SetUp]
        public void SetUp()
        {
            // The list and the detail, as they stay for the past jobs and until the fleet has been read (26 Dec).
            MapJobsView.BoardOff = true;
            ClientJobsRuntime.HoldNoSessionForTests();
            MapCommandShell.HoldPosedScreenForTests = true;
            _now = DateTime.UtcNow;
            MapDispatchDemo.UseClockForTests(() => _now);
        }

        [TearDown]
        public void TearDown()
        {
            MapJobsView.BoardOff = false;
            MapDispatchDemo.End();
            MapDispatchDemo.UseClockForTests(null);
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            MapRoutePreview.Clear();
            MapJobsStore.ClearTrusted();
            ClientJobsRuntime.ReleaseNoSessionForTests();
            MapCommandShell.HoldPosedScreenForTests = false;
        }

        [UnityTest]
        public IEnumerator CityJob_OneTapOpensTheBigScreenAndCloseOrBackKeepsTheMap()
        {
            yield return SceneManager.LoadSceneAsync(AppNavigation.MapSceneName, LoadSceneMode.Single);
            yield return null;
            yield return null;
            MapJobsStore.ClearOverride();
            MapDispatch.ResetForTests();
            var scene = SceneManager.GetActiveScene();
            var shell = MapCommandShell.Attach(scene);
            Assert.IsNotNull(shell);
            var rig = UnityEngine.Object.FindAnyObjectByType<MapCameraRig>();
            Assert.IsNotNull(rig);
            var camera = rig.GetComponent<Camera>();
            shell.Apply(Width, Height, new Rect(0f, 0f, Width, Height));
            MapDispatchDemo.Begin();
            shell.ShowCity("tr-06-ankara");
            yield return Settle(10);
            // Selecting a city may slide the map so the city stays clear of the glass panel (MapCameraRig's city
            // slide); the pose is taken once that slide has ended.
            yield return WaitForStillCamera(camera, "city selected");

            // The map as the player left it (not panned: a reframe for the changed panels would show up here).
            var pose = Pose(camera);

            var panel = shell.CityPanel;
            Assert.Greater(panel.OfferRowCount, 0);
            SelectThenGo(shell, 0, "first open");
            yield return Settle(3);
            var jobs = shell.Management.Jobs;
            Assert.IsTrue(shell.Management.Expanded, "Go to job: the big job screen, no compact step");
            Assert.AreEqual(MapDispatchDemo.JobYalova, jobs.SelectedId);
            Assert.IsTrue(jobs.DetailVisible);
            Assert.IsTrue(jobs.RouteCard.Visible, "route, truck & driver and depart show");
            AssertPose(pose, camera, "opening");

            // Owner request (21 Dec, the Fleet pattern; fb14 had it on a short viewport only): the detail has no × of its
            // own on any screen; the panel's × is the one close (a job opened from the city returns to the city panel).
            Assert.IsFalse(jobs.DetailCloseVisible, "one close: the panel's");
            Click(shell.Management.CloseButton);
            yield return Settle(10);
            Assert.IsFalse(shell.ManagementOpen, "the big screen closed");
            Assert.AreEqual(MapCommandShell.PanelState.City, shell.State, "back at the city panel");
            Assert.AreEqual("tr-06-ankara", shell.ShownCity);
            AssertPose(pose, camera, "close");

            // Again, leaving with the panel's own close button.
            SelectThenGo(shell, 0, "second open");
            yield return Settle(3);
            Assert.IsTrue(shell.Management.Expanded);
            Click(shell.Management.CloseButton);
            yield return Settle(10);
            Assert.AreEqual(MapCommandShell.PanelState.City, shell.State);
            AssertPose(pose, camera, "panel close");
        }

        [UnityTest]
        public IEnumerator TruckOnTheRoad_TapOpensItsCard()
        {
            yield return SceneManager.LoadSceneAsync(AppNavigation.MapSceneName, LoadSceneMode.Single);
            yield return null;
            yield return null;
            MapJobsStore.ClearOverride();
            MapDispatch.ResetForTests();
            var scene = SceneManager.GetActiveScene();
            var shell = MapCommandShell.Attach(scene);
            shell.Apply(Width, Height, new Rect(0f, 0f, Width, Height));
            MapDispatchDemo.Begin();
            const string job = MapDispatchDemo.JobYalova;
            Assert.IsTrue(MapDispatch.Jobs.TryGet(job, out var offer));
            Assert.IsTrue(MapDispatch.ChooseRoute(job, offer.RouteOptions[0].RouteId));
            Assert.IsTrue(MapDispatch.TryAccept(job));
            Assert.IsTrue(MapDispatch.Jobs.TryGet(job, out var accepted));
            MapJobsEquipmentSelection.Sync(accepted, MapDispatch.Jobs, MapDispatch.Fleet);
            Assert.IsTrue(MapDispatch.TryStart(job));
            shell.CloseContext();
            var layer = MapRouteLayer.Current;
            Assert.IsNotNull(layer, "the map scene has its route layer");
            // The card is a DontSave child of the map canvas (MapTruckCard.AttachTo on scene load), and
            // FindAnyObjectByType does not return DontSave objects: look it up in the scene's own hierarchy.
            var card = InScene<MapTruckCard>(scene);
            Assert.IsNotNull(card, "the map scene has its truck card");
            var camera = UnityEngine.Object.FindAnyObjectByType<MapCameraRig>().GetComponent<Camera>();

            // A third of the way: the truck is on the road, between Ankara and Yalova.
            Assert.IsTrue(MapCountdownCopy.TryUtc(MapDispatch.Road.Items[0].ExpectedArrivalAt, out var arrival));
            _now += TimeSpan.FromTicks((arrival - _now).Ticks / 3);
            yield return Settle((int)(MapRouteLayer.DrawSeconds * 60f) + 10);
            var slot = -1;
            for (var i = 0; i < MapRouteLayer.MaxRoutes; i++)
            {
                if (layer.SlotKey(i).Length > 0)
                    slot = i;
            }

            Assert.GreaterOrEqual(slot, 0, "the demo delivery's truck shows");
            Assert.IsTrue(layer.SlotTimed(slot));
            Assert.That(layer.SlotShare(slot), Is.InRange(0.05f, 0.95f));
            var centre = new Vector2(camera.transform.position.x, camera.transform.position.y);
            layer.Place(centre, camera.orthographicSize, Width, Height, null, 0);
            var p = layer.SlotVehicle(slot).transform.localPosition;
            var at = MapMarkerLod.ToScreen(new Vector2(p.x, p.y), centre, MapMarkerLod.UnitsPerPixel(camera.orthographicSize, Height), Width, Height);
            Assert.IsTrue(card.Tap(layer, at + new Vector2(10f, -8f), centre, camera.orthographicSize, Width, Height), "a tap near the truck opens its card");
            Assert.IsTrue(card.Showing);
            StringAssert.StartsWith(MapDispatchDemo.PlateA + " · " + MapDispatchDemo.DriverNameA, card.CopyText);
            Assert.AreEqual(3, card.CopyText.Split('\n').Length, card.CopyText);
        }

        /// <summary>
        /// Owner test fb12 1 in the running map scene: Ankara → Manisa (the emulator's single-route offer, parsed by
        /// the client), selected and opened with "Go to job", shows the big job screen right in the next rendered frame: whole step tab names, the
        /// route row in view on 1920×1080, no gap under the title, and nothing that a later frame or layout still
        /// changes. tr, en and de; 844×390 and 1920×1080. No scroll and no waiting beyond the one frame.
        /// </summary>
        [UnityTest]
        public IEnumerator CityJob_RealSingleRouteOffer_TheFirstFrameIsWhole_TrEnDe_844And1920()
        {
            var screens = new[] { new Vector2(844f, 390f), new Vector2(1920f, 1080f) };
            var safes = new[] { new Rect(47f, 21f, 750f, 369f), new Rect(0f, 0f, 1920f, 1080f) };
            var locales = new[] { LocaleCodes.Turkish, LocaleCodes.English, LocaleCodes.German };
            foreach (var locale in locales)
            {
                for (var s = 0; s < screens.Length; s++)
                {
                    var label = locale + " " + screens[s].x + "x" + screens[s].y;
                    // A fresh load each time: the job screen is built anew, as at the player's first open.
                    yield return SceneManager.LoadSceneAsync(AppNavigation.MapSceneName, LoadSceneMode.Single);
                    yield return null;
                    for (var wait = 0; wait < 600 && !LocaleService.IsReady; wait++)
                        yield return null;
                    Assert.IsTrue(LocaleService.IsReady, label + " localization is ready");
                    Assert.IsTrue(LocaleService.TrySelect(locale), label);
                    MapJobsStore.ClearOverride();
                    MapDispatch.ResetForTests();
                    Assert.IsTrue(MapJobsStore.TryApplyTrusted(Fb12EmulatorOffers.Snapshot(Fb12EmulatorOffers.Page("lc_cargo_fresh_produce_v1", "14500"))), label);
                    var shell = MapCommandShell.Attach(SceneManager.GetActiveScene());
                    shell.Apply(screens[s].x, screens[s].y, safes[s]);
                    shell.ShowCity("tr-06-ankara");
                    yield return Settle(3);

                    var panel = shell.CityPanel;
                    var index = -1;
                    for (var i = 0; i < panel.OfferRowCount; i++)
                    {
                        if (panel.OfferId(i) == Fb12EmulatorOffers.Manisa)
                            index = i;
                    }

                    Assert.GreaterOrEqual(index, 0, label + " Ankara lists the Manisa job");
                    SelectThenGo(shell, index, label);
                    // The frame the player sees first.
                    yield return null;
                    var jobs = shell.Management.Jobs;
                    Assert.AreEqual(Fb12EmulatorOffers.Manisa, jobs.SelectedId, label);
                    var shown = Fb12JobScreenChecks.Snapshot(jobs.transform);
                    Fb12JobScreenChecks.AssertFirstFrame(jobs, label);
                    // Later frames (the scroll rect's own passes, the countdown poll) change nothing either.
                    yield return Settle(3);
                    Assert.AreEqual(shown, Fb12JobScreenChecks.Snapshot(jobs.transform), label + " a later frame moved or changed something");
                }
            }

            LocaleService.TrySelect(LocaleCodes.English);
            MapJobsStore.ClearTrusted();
        }

        /// <summary>
        /// fb13 (owner decision on fb12 open point 1) in the running scene: on a short viewport (844×390, 932×430)
        /// "Go to job" opens the selected job unscrolled with the pinned one-line head (name · km · reward · countdown), the whole step tabs
        /// and the first route row in view, one rendered frame after the click; Manisa and the longest names.
        /// </summary>
        [UnityTest]
        public IEnumerator CityJob_OnAPhone_TheFirstFrameHasThePinnedHeadTabsAndRouteRow_TrEnDe_844And932()
        {
            var screens = new[] { new Vector2(844f, 390f), new Vector2(932f, 430f) };
            var safes = new[] { new Rect(47f, 21f, 750f, 369f), new Rect(59f, 21f, 814f, 409f) };
            var locales = new[] { LocaleCodes.Turkish, LocaleCodes.English, LocaleCodes.German };
            var jobsToOpen = new[]
            {
                new[] { "tr-06-ankara", Fb12EmulatorOffers.Manisa },
                new[] { "tr-46-kahramanmaras", Fb12EmulatorOffers.KahramanmarasAfyon }
            };
            foreach (var job in jobsToOpen)
            {
                foreach (var locale in locales)
                {
                    for (var s = 0; s < screens.Length; s++)
                    {
                        var label = locale + " " + screens[s].x + "x" + screens[s].y + " " + job[0];
                        yield return SceneManager.LoadSceneAsync(AppNavigation.MapSceneName, LoadSceneMode.Single);
                        yield return null;
                        for (var wait = 0; wait < 600 && !LocaleService.IsReady; wait++)
                            yield return null;
                        Assert.IsTrue(LocaleService.IsReady, label + " localization is ready");
                        Assert.IsTrue(LocaleService.TrySelect(locale), label);
                        MapJobsStore.ClearOverride();
                        MapDispatch.ResetForTests();
                        Assert.IsTrue(MapJobsStore.TryApplyTrusted(Fb12EmulatorOffers.Snapshot(Fb12EmulatorOffers.LongNamesPage())), label);
                        var shell = MapCommandShell.Attach(SceneManager.GetActiveScene());
                        shell.Apply(screens[s].x, screens[s].y, safes[s]);
                        shell.ShowCity(job[0]);
                        yield return Settle(3);

                        var panel = shell.CityPanel;
                        var index = -1;
                        for (var i = 0; i < panel.OfferRowCount; i++)
                        {
                            if (panel.OfferId(i) == job[1])
                                index = i;
                        }

                        Assert.GreaterOrEqual(index, 0, label + " the city lists the job");
                        SelectThenGo(shell, index, label);
                        // The frame the player sees first.
                        yield return null;
                        var jobs = shell.Management.Jobs;
                        Assert.AreEqual(job[1], jobs.SelectedId, label);
                        var shown = Fb12JobScreenChecks.Snapshot(jobs.transform);
                        Fb12JobScreenChecks.AssertFirstFrame(jobs, label);
                        if (job[1] == Fb12EmulatorOffers.Manisa)
                        {
                            Assert.IsTrue(jobs.HeadShowsReward, label + " Manisa's line carries the reward");
                            Fb12JobScreenChecks.AssertOfferCountdownShowsOnce(jobs, label);
                        }

                        // fb14: the countdown is named as the offer's (checked in AssertCompactHead), and one × stays.
                        if (jobs.HeadShowsCountdown)
                            StringAssert.Contains(Fb12JobScreenChecks.OfferLabel(), jobs.DetailHeadTailLabel.text, label + " the head names the offer countdown");
                        Fb12JobScreenChecks.AssertOneCloseInTheCorner(jobs, screens[s].x, screens[s].y, label);
                        yield return Settle(3);
                        Assert.AreEqual(shown, Fb12JobScreenChecks.Snapshot(jobs.transform), label + " a later frame moved or changed something");
                        Fb12JobScreenChecks.AssertHeadStaysPinned(jobs, label);
                    }
                }
            }

            LocaleService.TrySelect(LocaleCodes.English);
            MapJobsStore.ClearTrusted();
        }

        /// <summary>A component anywhere under <paramref name="scene"/>'s roots, inactive and DontSave objects included.</summary>
        static T InScene<T>(Scene scene) where T : Component
        {
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var found = roots[i].GetComponentInChildren<T>(true);
                if (found != null)
                    return found;
            }

            return null;
        }

        static IEnumerator Settle(int frames)
        {
            for (var i = 0; i < frames; i++)
                yield return null;
            Canvas.ForceUpdateCanvases();
        }

        static Vector4 Pose(Camera camera)
        {
            var p = camera.transform.position;
            return new Vector4(p.x, p.y, p.z, camera.orthographicSize);
        }

        static void AssertPose(Vector4 pose, Camera camera, string what)
        {
            var now = Pose(camera);
            Assert.AreEqual(pose.x, now.x, 1e-4f, what + ": the camera did not move (x)");
            Assert.AreEqual(pose.y, now.y, 1e-4f, what + ": the camera did not move (y)");
            Assert.AreEqual(pose.w, now.w, 1e-4f, what + ": the zoom did not change");
        }

        /// <summary>
        /// Visual identity step 5 (owner, 16 December): a tap on a city card only selects it and draws its route, the
        /// city panel stays and nothing opens; the fixed "Go to job" button opens the selected job. Both are clicks as
        /// the input module delivers them.
        /// </summary>
        static void SelectThenGo(MapCommandShell shell, int index, string label)
        {
            var panel = shell.CityPanel;
            Click(panel.OfferButton(index));
            Assert.IsTrue(panel.OfferSelected(index), label + ": a tap selects the card");
            Assert.IsFalse(shell.ManagementOpen, label + ": a tap on a card opens nothing");
            Assert.AreEqual(MapCommandShell.PanelState.City, shell.State, label + ": the city panel stays");
            Assert.IsTrue(panel.GoVisible, label + ": the primary button is there with the cards");
            Click(panel.GoButton);
        }

        /// <summary>The longest the map may keep moving after a city is selected before the test fails.</summary>
        const float CameraSettleSeconds = 1.5f;

        /// <summary>
        /// Waits for the camera to stand still (the same pose for five frames in a row). The city slide lasts
        /// <see cref="MapCameraRig.CitySlideSeconds"/>; a camera still moving after
        /// <see cref="CameraSettleSeconds"/> fails the test.
        /// </summary>
        static IEnumerator WaitForStillCamera(Camera camera, string what)
        {
            const int stillFrames = 5;
            var waited = 0f;
            var still = 0;
            var last = Pose(camera);
            while (still < stillFrames)
            {
                Assert.Less(waited, CameraSettleSeconds, what + ": the camera is still moving");
                yield return null;
                waited += Time.unscaledDeltaTime;
                var now = Pose(camera);
                still = now == last ? still + 1 : 0;
                last = now;
            }

            Canvas.ForceUpdateCanvases();
        }

        /// <summary>A click the way the input module delivers it to the button's click handler.</summary>
        static void Click(Button button)
        {
            Assert.IsNotNull(button);
            Assert.IsTrue(button.gameObject.activeInHierarchy, button.name + " is shown");
            Assert.IsTrue(button.IsInteractable(), button.name + " is interactable");
            var data = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(button.gameObject, data, ExecuteEvents.pointerClickHandler);
        }
    }
}
