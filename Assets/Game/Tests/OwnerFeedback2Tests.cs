using System;
using System.Collections.Generic;
using System.Globalization;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner's second Unity test (fb2): countdowns instead of raw ISO times, the job card's step tabs take taps,
    /// a shown accept takes the tap and answers with the hold line while live commands are off, and nothing
    /// decorative catches taps meant for a control.
    /// </summary>
    public sealed class OwnerFeedback2Tests
    {
        static readonly CultureInfo Turkish = LocalizedFormatting.CultureForLocale(LocaleCodes.Turkish);
        static readonly CultureInfo English = LocalizedFormatting.CultureForLocale(LocaleCodes.English);
        static readonly CultureInfo German = LocalizedFormatting.CultureForLocale(LocaleCodes.German);
        static readonly DateTime Server = new DateTime(2026, 12, 12, 12, 6, 0, DateTimeKind.Utc);

        GameObject _root;
        ClientEnvironmentSettings _settings;
        Func<string, string> _resolve;

        [SetUp]
        public void SetUp()
        {
            ClientServerClock.ResetForTests();
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            MapJobsStore.ClearOverride();
            _resolve = MapDispatchCard.Resolve;
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            if (_settings != null)
                Object.DestroyImmediate(_settings);
            MapDispatchCard.Resolve = _resolve;
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            MapRoutePreview.Clear();
            MapJobsStore.ClearOverride();
            MapJobsStore.ClearTrusted();
            FirebaseClient.ResetForTests();
            ClientConnectionAuthorization.ResetForTests();
            ClientEmulatorLiveAuthorization.ResetForTests();
            ClientJobsRuntime.ResetForTests();
            MapJobsContractsRead.ResetForTests();
            MapJobsAccept.ResetForTests();
            ClientServerClock.ResetForTests();
        }

        // --- Countdown formatting ---------------------------------------------------------------------------

        [Test]
        public void Countdown_UsesWholeMinutesThenHoursInEachLanguage()
        {
            var fourteen = TimeSpan.FromMinutes(14) + TimeSpan.FromSeconds(59);
            Assert.AreEqual("14 dk", LocalizedFormatting.Countdown(fourteen, Turkish), "a minute not yet passed is not counted");
            Assert.AreEqual("14 min", LocalizedFormatting.Countdown(fourteen, English));
            Assert.AreEqual("14 Min.", LocalizedFormatting.Countdown(fourteen, German));

            var hourFive = TimeSpan.FromMinutes(65);
            Assert.AreEqual("1 sa 5 dk", LocalizedFormatting.Countdown(hourFive, Turkish));
            Assert.AreEqual("1 h 5 min", LocalizedFormatting.Countdown(hourFive, English));
            Assert.AreEqual("1 Std. 5 Min.", LocalizedFormatting.Countdown(hourFive, German));
            Assert.AreEqual("1 sa", LocalizedFormatting.Countdown(TimeSpan.FromMinutes(60), Turkish));
            Assert.AreEqual("59 dk", LocalizedFormatting.Countdown(TimeSpan.FromMinutes(59.9), Turkish));
            Assert.AreEqual("1 g 2 sa", LocalizedFormatting.Countdown(TimeSpan.FromHours(26.5), Turkish));
            Assert.AreEqual("2 d", LocalizedFormatting.Countdown(TimeSpan.FromHours(48), English));
        }

        [Test]
        public void Countdown_UnderAMinuteAndExpiredAreLeftToTheCaller()
        {
            Assert.AreEqual(CountdownState.UnderMinute, LocalizedFormatting.CountdownStateOf(TimeSpan.FromSeconds(59)));
            Assert.AreEqual("", LocalizedFormatting.Countdown(TimeSpan.FromSeconds(59), Turkish));
            Assert.AreEqual(CountdownState.Expired, LocalizedFormatting.CountdownStateOf(TimeSpan.Zero));
            Assert.AreEqual(CountdownState.Expired, LocalizedFormatting.CountdownStateOf(TimeSpan.FromMinutes(-3)));
            Assert.AreEqual("", LocalizedFormatting.Countdown(TimeSpan.FromMinutes(-3), English));
            Assert.AreEqual(CountdownState.Running, LocalizedFormatting.CountdownStateOf(TimeSpan.FromMinutes(1)));
            Assert.AreEqual(0L, LocalizedFormatting.CountdownMinutes(TimeSpan.FromSeconds(30)));
            Assert.Throws<ArgumentNullException>(() => LocalizedFormatting.Countdown(TimeSpan.FromMinutes(5), null));
        }

        [Test]
        public void OfferCountdown_ReadsAsTheOwnerAskedInEachLanguage()
        {
            Assert.AreEqual("Teklif bitişine 14 dk", MapCountdownCopy.Offer(TimeSpan.FromMinutes(14), Turkish, Copy("tr")));
            Assert.AreEqual("Offer ends in 14 min", MapCountdownCopy.Offer(TimeSpan.FromMinutes(14), English, Copy("en")));
            Assert.AreEqual("Angebot endet in 14 Min.", MapCountdownCopy.Offer(TimeSpan.FromMinutes(14), German, Copy("de")));
            Assert.AreEqual("Teklif bitişine 1 sa 5 dk", MapCountdownCopy.Offer(TimeSpan.FromMinutes(65), Turkish, Copy("tr")));
            Assert.AreEqual("Teklif bitişine 1 dk'dan az", MapCountdownCopy.Offer(TimeSpan.FromSeconds(20), Turkish, Copy("tr")));
            Assert.AreEqual("Offer ends in less than 1 min", MapCountdownCopy.Offer(TimeSpan.FromSeconds(20), English, Copy("en")));
            Assert.AreEqual("Angebot endet in weniger als 1 Min.", MapCountdownCopy.Offer(TimeSpan.FromSeconds(20), German, Copy("de")));
            Assert.AreEqual("Süresi doldu", MapCountdownCopy.Offer(TimeSpan.FromSeconds(-1), Turkish, Copy("tr")));
            Assert.AreEqual("Expired", MapCountdownCopy.Offer(TimeSpan.Zero, English, Copy("en")));
            Assert.AreEqual("Abgelaufen", MapCountdownCopy.Offer(TimeSpan.Zero, German, Copy("de")));
        }

        [Test]
        public void ArrivalCountdown_ReadsInEachLanguage()
        {
            Assert.AreEqual("Varışa 2 sa 10 dk", MapCountdownCopy.Arrival(TimeSpan.FromMinutes(130), Turkish, Copy("tr")));
            Assert.AreEqual("Arrives in 2 h 10 min", MapCountdownCopy.Arrival(TimeSpan.FromMinutes(130), English, Copy("en")));
            Assert.AreEqual("Ankunft in 2 Std. 10 Min.", MapCountdownCopy.Arrival(TimeSpan.FromMinutes(130), German, Copy("de")));
            Assert.AreEqual("Varmak üzere", MapCountdownCopy.Arrival(TimeSpan.FromMinutes(-1), Turkish, Copy("tr")));
        }

        [Test]
        public void CountdownBucket_ChangesOnlyWhenTheShownTextChanges()
        {
            Assert.AreEqual(14L, MapCountdownCopy.Bucket(TimeSpan.FromSeconds(14 * 60 + 59)));
            Assert.AreEqual(14L, MapCountdownCopy.Bucket(TimeSpan.FromSeconds(14 * 60)));
            Assert.AreEqual(13L, MapCountdownCopy.Bucket(TimeSpan.FromSeconds(14 * 60 - 1)));
            Assert.AreEqual(0L, MapCountdownCopy.Bucket(TimeSpan.FromSeconds(59)));
            Assert.AreEqual(-1L, MapCountdownCopy.Bucket(TimeSpan.Zero));
            Assert.IsFalse(MapCountdownCopy.TryUtc("", out _));
            Assert.IsFalse(MapCountdownCopy.TryUtc("not a time", out _));
            Assert.IsTrue(MapCountdownCopy.TryUtc("2026-12-12T12:20:00.000Z", out var utc));
            Assert.AreEqual(new DateTime(2026, 12, 12, 12, 20, 0, DateTimeKind.Utc), utc);
        }

        [Test]
        public void CountdownKeys_AreInTheCodeTableForAllThreeLanguages()
        {
            string[] keys =
            {
                OpsContent.CountdownOfferEnds, OpsContent.CountdownUnderMinute, OpsContent.CountdownExpired,
                OpsContent.CountdownArrival, OpsContent.CountdownArrivalDue, OpsContent.RouteStepAssignLocked,
                OpsContent.RouteStepDepartLocked
            };
            for (var i = 0; i < keys.Length; i++)
            {
                Assert.Contains(keys[i], OpsContent.Keys, keys[i]);
                Assert.IsFalse(string.IsNullOrWhiteSpace(Copy("en")(keys[i])), keys[i]);
                Assert.IsFalse(string.IsNullOrWhiteSpace(Copy("tr")(keys[i])), keys[i]);
                Assert.IsFalse(string.IsNullOrWhiteSpace(Copy("de")(keys[i])), keys[i]);
            }
        }

        // --- Server clock ---------------------------------------------------------------------------------

        [Test]
        public void ServerClock_CountsFromTheEnvelopeTimeNotTheDeviceClock()
        {
            // The device clock is 7 minutes fast; the backend's serverTime corrects it.
            var device = Server.AddMinutes(7);
            ClientServerClock.DeviceUtc = () => device;
            Assert.IsFalse(ClientServerClock.Known);
            Assert.AreEqual(device, ClientServerClock.UtcNow, "before any envelope the device clock is used");
            ClientServerClock.Observe("2026-12-12T12:06:00.000Z");
            Assert.IsTrue(ClientServerClock.Known);
            Assert.AreEqual(Server, ClientServerClock.UtcNow);
            var expires = new DateTime(2026, 12, 12, 12, 20, 0, DateTimeKind.Utc);
            Assert.AreEqual(TimeSpan.FromMinutes(14), ClientServerClock.Until(expires));
            device = device.AddSeconds(30);
            Assert.AreEqual(TimeSpan.FromSeconds(13 * 60 + 30), ClientServerClock.Until(expires), "time runs on by the device clock");
            ClientServerClock.Observe("garbage");
            Assert.AreEqual(Server.AddSeconds(30), ClientServerClock.UtcNow, "an unreadable time changes nothing");
        }

        [Test]
        public void ServerClock_ReadEnvelopesFeedIt()
        {
            var device = Server.AddMinutes(-3);
            ClientServerClock.DeviceUtc = () => device;
            ClientConnectionAuthorization.ApproveForTests();
            var read = new ClientReadSession();
            read.SetInvoker((_, __) => Envelope("2026-12-12T12:06:00.000Z", new Dictionary<string, object>()));
            var outcome = read.Read(ClientCallableCatalog.GetMyContracts, ReadyStatus(), true, null);
            Assert.IsTrue(outcome.Ok, outcome.Fault.ToString());
            Assert.AreEqual(Server, ClientServerClock.UtcNow);
        }

        // --- Accept under the live hold ---------------------------------------------------------------------

        [Test]
        public void Accept_WithHeldCommands_TakesTheTapAndShowsTheHoldLineWithoutSending()
        {
            ClientConnectionAuthorization.ApproveForTests();
            _settings = ValidLocal();
            var read = new ClientReadSession();
            read.SetInvoker((_, __) => Envelope("2026-12-12T12:06:00.000Z", Page(Offered())));
            // Bound without a command invoker: what a client with live commands off has.
            ClientJobsRuntime.BindForTests(ReadyStatus(), read, _settings);
            ClientJobsRuntime.NotifyAuth("uid-a");
            Assert.IsTrue(MapJobsStore.Current.TryGet(OfferId, out var item));
            Assert.IsTrue(MapJobsAccept.CanShow(item, MapJobsStore.Current));
            Assert.IsTrue(MapJobsAccept.CanPress(item, MapJobsStore.Current), "the button takes the tap");
            Assert.IsFalse(MapJobsAccept.CanInteract(item, MapJobsStore.Current), "no command can go out");

            Assert.IsFalse(MapJobsAccept.TryBegin(OfferId, ""));
            Assert.AreEqual(OpsContent.ErrorLiveHold, MapJobsAccept.MessageKey);
            Assert.AreEqual("LIVE_HOLD", MapJobsAccept.DetailsCode);
            Assert.AreEqual(0, ClientFunctionsCommandInvoker.CallAsyncAttempts);
            Assert.AreEqual(0, ClientJobsRuntime.Commands != null ? ClientJobsRuntime.Commands.InvokeCount : 0);
            Assert.IsTrue(MapJobsAccept.CanPress(item, MapJobsStore.Current), "a refused tap leaves the button usable");
        }

        [Test]
        public void Accept_ThroughTheCommandInvokerUnderLiveHold_ShowsTheHoldLine()
        {
            ClientConnectionAuthorization.ApproveForTests();
            _settings = ValidLocal();
            var read = new ClientReadSession();
            read.SetInvoker((_, __) => Envelope("2026-12-12T12:06:00.000Z", Page(Offered())));
            ClientJobsRuntime.BindForTests(ReadyStatus(), read, _settings);
            // The runtime adapter: it refuses with LIVE_HOLD before any Functions call.
            ClientJobsRuntime.SetCommandAsyncInvokerForTests(ClientFunctionsCommandInvoker.Invoke);
            ClientJobsRuntime.NotifyAuth("uid-a");
            MapJobsAccept.TryBegin(OfferId, "");
            Assert.AreEqual(OpsContent.ErrorLiveHold, MapJobsAccept.MessageKey);
            Assert.AreEqual(0, ClientFunctionsCommandInvoker.CallAsyncAttempts, "nothing reached Functions");
        }

        // --- Step tabs and the raycast guard ------------------------------------------------------------------

        [Test]
        public void StepTabs_AreButtonsThatReportTheirStep()
        {
            MapDispatchCard.Resolve = key => key;
            MapDispatchDemo.Begin();
            var tapped = new List<int>();
            _root = new GameObject("StepRoot", typeof(RectTransform), typeof(Canvas));
            ((RectTransform)_root.transform).sizeDelta = new Vector2(640f, 900f);
            var card = MapDispatchCard.Create(_root.transform, Font(), null, tapped.Add);
            card.Present(Job(MapDispatchDemo.JobYalova), MapDispatch.Road, true);
            card.Layout(620f, 22, 18, 15, 17, 48f);
            for (var i = 0; i < 3; i++)
            {
                var button = card.StepButton(i);
                Assert.IsNotNull(button, "step " + i);
                Assert.IsTrue(button.interactable, "step " + i);
                Assert.IsTrue(((Image)button.targetGraphic).raycastTarget, "step " + i);
                button.onClick.Invoke();
            }

            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, tapped);
            card.Hide();
            Assert.IsFalse(card.TapStep(1), "a hidden card takes no step tap");
        }

        [Test]
        public void JobDetail_StepTabsExplainWhatIsNotOpenYet()
        {
            MapDispatchDemo.Begin();
            var view = JobsView();
            view.Select(MapDispatchDemo.JobYalova);
            view.OnStepTapped(1);
            Assert.AreEqual(OpsContent.RouteStepAssignLocked, MapDispatch.MessageFor(MapDispatchDemo.JobYalova));
            view.OnStepTapped(2);
            Assert.AreEqual(OpsContent.RouteStepDepartLocked, MapDispatch.MessageFor(MapDispatchDemo.JobYalova));
            view.OnStepTapped(0);
            Assert.AreEqual(0f, view.DetailScrollY, 0.01f, "the route section is at the top");
        }

        // --- Owner decision 13 Dec ("kabul → yola çık", replaces fb3 a): with its truck and driver picked, a successful
        // accept goes straight to the depart step; without both it stays on the truck & driver step -----------------

        [Test]
        [JobsListScreen]
        public void Accept_DemoSuccessWithTruckAndDriverPickedGoesStraightToTheDepartStep()
        {
            MapDispatchCard.Resolve = Copy("tr");
            MapDispatchDemo.Begin();
            var view = JobsView(420f);
            view.Select(MapDispatchDemo.JobYalova);
            var card = view.RouteCard;
            Assert.IsTrue(card.StepCurrent(0), "an offer starts on the route step");
            Assert.IsFalse(card.CrewVisible, "an offer has no truck & driver summary");
            Assert.AreEqual(0f, view.DetailScrollY, 0.01f);

            Assert.IsTrue(view.TryAccept(), "the demo accept is sent");
            Assert.AreEqual(MapJobContractStatus.Accepted, Job(MapDispatchDemo.JobYalova).ContractStatus);
            Assert.IsNull(view.AcceptFollow, "the move happened");
            Assert.AreEqual(MapDispatchDemo.TruckA, MapJobsEquipmentSelection.TruckId, "the picker chose the free truck");
            Assert.AreEqual(MapDispatchDemo.DriverA, MapJobsEquipmentSelection.DriverId, "and the free driver");
            Assert.IsTrue(card.StepCurrent(2), "the depart step is current");
            Assert.IsFalse(card.StepCurrent(1));
            Assert.IsFalse(card.StepCurrent(0));
            Assert.IsTrue(card.CrewVisible, "the depart step shows the picked truck and driver");
            Assert.AreEqual("06 LX 001 · Murat K.", card.CrewLine, "the backend's plate and driver name (demo values), nothing made up");
            Assert.AreEqual("Değiştir", card.CrewChangeLabel.text);
            Assert.IsTrue(card.DepartInteractable);
            var moved = view.DetailScrollY;
            Assert.Greater(moved, 0f, "the detail scrolled to the depart step");
            Assert.GreaterOrEqual(
                view.EquipmentTop,
                0f,
                "the picker stays in the card for a later change");

            // The same place the player reaches by tapping the depart tab.
            view.OnStepTapped(0);
            view.OnStepTapped(2);
            Assert.AreEqual(moved, view.DetailScrollY, 0.01f, "the detail scrolled to the depart step");
        }

        [Test]
        public void Accept_DemoSuccessWithoutAFreeTruckAndDriverStaysOnTheTruckAndDriverStep()
        {
            MapDispatchDemo.Begin();
            // Accepted while a truck was free; then both demo trucks and drivers leave on other jobs. (Owner, 23 Dec: with
            // none free the accept itself is refused, MapFleetJobsTests.)
            Assert.IsTrue(MapDispatch.TryAccept(MapDispatchDemo.JobYalova));
            Depart(MapDispatchDemo.JobKayseri);
            Depart(MapDispatchDemo.JobAntalya);
            var view = JobsView(420f);
            view.SetCategory(MapJobCategory.Active);
            view.Select(MapDispatchDemo.JobYalova);
            var card = view.RouteCard;
            Assert.AreEqual(MapJobContractStatus.Accepted, Job(MapDispatchDemo.JobYalova).ContractStatus);
            Assert.IsEmpty(MapJobsEquipmentSelection.TruckId, "no free truck to pick");
            Assert.IsTrue(card.StepCurrent(1), "the truck & driver step is current");
            Assert.IsFalse(card.StepCurrent(2));
            Assert.IsFalse(card.CrewVisible, "no summary without a picked truck and driver");
            Assert.GreaterOrEqual(view.EquipmentTop, 0f, "the picker is shown");
            view.OnStepTapped(1);
            var moved = view.DetailScrollY;

            // The same place the player reaches by tapping the step tab.
            view.OnStepTapped(0);
            view.OnStepTapped(1);
            Assert.AreEqual(moved, view.DetailScrollY, 0.01f, "the detail scrolled to the truck & driver picker");
        }

        /// <summary>Accepts and departs a demo job with the truck and driver the picker chooses.</summary>
        internal static void Depart(string contractId)
        {
            Assert.IsTrue(MapDispatch.Jobs.TryGet(contractId, out var offer), contractId);
            MapDispatch.ChooseRoute(contractId, offer.RouteOptions[0].RouteId);
            Assert.IsTrue(MapDispatch.TryAccept(contractId), contractId);
            var accepted = Job(contractId);
            MapJobsEquipmentSelection.Sync(accepted, MapDispatch.Jobs, MapDispatch.Fleet);
            Assert.IsTrue(MapDispatch.TryStart(contractId), contractId);
            MapJobsEquipmentSelection.Clear();
        }

        [Test]
        public void Accept_UnderLiveHoldLeavesTheCardOnTheRouteStep()
        {
            MapDispatchDemo.End();
            ClientConnectionAuthorization.ApproveForTests();
            _settings = ValidLocal();
            var read = new ClientReadSession();
            // A v4 offer carries its route options; without them the job card (and its step tabs) is not shown.
            read.SetInvoker((_, __) => Envelope("2026-12-12T12:06:00.000Z", Page(OfferedWithRoute())));
            ClientJobsRuntime.BindForTests(ReadyStatus(), read, _settings);
            ClientJobsRuntime.SetCommandAsyncInvokerForTests(ClientFunctionsCommandInvoker.Invoke);
            ClientJobsRuntime.NotifyAuth("uid-a");
            var view = JobsView();
            view.Select(OfferId);
            Assert.IsTrue(view.RouteCard.StepsShown, "the live offer shows the job card's step tabs");
            Assert.IsTrue(view.RouteCard.StepCurrent(0), "an offer starts on the route step");
            var before = view.DetailScrollY;

            Assert.IsFalse(view.TryAccept(), "LIVE_HOLD refuses the accept");
            Assert.AreEqual(OpsContent.ErrorLiveHold, MapJobsAccept.MessageKey);
            Assert.IsNull(view.AcceptFollow, "nothing to follow");
            Assert.IsTrue(MapJobsStore.Current.TryGet(OfferId, out var item));
            Assert.AreEqual(MapJobContractStatus.Offered, item.ContractStatus);
            Assert.IsTrue(view.RouteCard.StepCurrent(0), "the card stays on the route step");
            Assert.AreEqual(before, view.DetailScrollY, 0.01f, "the detail does not move");
        }

        // --- Owner decision 1 (fb6): the step tabs stay at the top of the detail while it scrolls -----------------

        [Test]
        [JobsListScreen]
        public void StepTabs_StayAtTheTopOfTheScrolledDetailAndTakeTaps()
        {
            MapDispatchDemo.Begin();
            // A short landscape screen: the detail scrolls.
            var view = JobsView(420f);
            view.Select(MapDispatchDemo.JobYalova);
            Canvas.ForceUpdateCanvases();
            var card = view.RouteCard;
            Assert.IsTrue(card.StepsShown);
            Assert.IsTrue(view.DetailScrollEnabled, "the detail scrolls on this screen");
            Assert.AreEqual(0f, view.DetailScrollY, 0.01f);
            Assert.IsFalse(card.StepsPinned, "unscrolled, the tabs sit in their place in the card");
            var natural = view.StepsViewportY;
            Assert.Greater(natural, 0f, "below the job's name and facts");
            Assert.Greater(
                card.StepsRow.parent.GetSiblingIndex(),
                view.DetailContent.GetSiblingIndex(),
                "the tabs are drawn after the scrolled content, so nothing in it covers them");

            // The accept scrolls the detail to the depart step (13 Dec), past the tabs' place: they stay on top.
            Assert.IsTrue(view.TryAccept());
            Canvas.ForceUpdateCanvases();
            Assert.Greater(view.DetailScrollY, natural, "the detail scrolled past the tabs' place");
            Assert.IsTrue(card.StepsPinned);
            Assert.AreEqual(0f, view.StepsViewportY, 0.01f, "the tabs are at the top of the detail");
            AssertTabsInside(card, view.DetailViewport);
            Assert.GreaterOrEqual(
                view.DepartStepTop - view.DetailScrollY,
                card.StepsHeight,
                "the depart step the detail scrolled to starts below the pinned tabs");

            // Pinned, they still take taps.
            var tapped = view.DetailScrollY;
            card.StepButton(0).onClick.Invoke();
            Assert.Less(view.DetailScrollY, tapped, "the route tab scrolled back to the route options");
            Assert.IsFalse(card.StepsPinned, "back at the route section the tabs are in their place again");

            // A drag (the scroll rect reports it) pins them again.
            var content = view.DetailContent;
            var room = Mathf.Max(0f, content.sizeDelta.y - view.DetailViewport.rect.height);
            content.anchoredPosition = new Vector2(0f, room);
            view.DetailScrollRect.onValueChanged.Invoke(Vector2.zero);
            Assert.IsTrue(card.StepsPinned);
            Assert.AreEqual(0f, view.StepsViewportY, 0.01f);
            AssertTabsInside(card, view.DetailViewport);
            card.StepButton(1).onClick.Invoke();
            Assert.GreaterOrEqual(
                view.EquipmentTop - view.DetailScrollY,
                card.StepsHeight + 8f - 0.01f,
                "the truck & driver tab brought the picker in under the pinned tabs");
        }

        static void AssertTabsInside(MapDispatchCard card, RectTransform viewport)
        {
            var outer = new Vector3[4];
            var inner = new Vector3[4];
            viewport.GetWorldCorners(outer);
            for (var i = 0; i < 3; i++)
            {
                var button = card.StepButton(i);
                Assert.IsTrue(button.IsActive() && button.interactable, "step " + i);
                ((RectTransform)button.transform).GetWorldCorners(inner);
                Assert.GreaterOrEqual(inner[0].y, outer[0].y - 0.01f, "step " + i + " is inside the viewport");
                Assert.LessOrEqual(inner[2].y, outer[2].y + 0.01f, "step " + i + " is inside the viewport");
            }
        }

        [Test]
        public void JobDetail_NoRaycastGraphicSitsAboveAControl()
        {
            MapDispatchDemo.Begin();
            var view = JobsView();
            view.Select(MapDispatchDemo.JobYalova);
            Canvas.ForceUpdateCanvases();
            var blockers = RaycastBlockers(view.transform);
            Assert.IsEmpty(blockers, string.Join("\n", blockers));
        }

        /// <summary>
        /// For every active, interactable button under <paramref name="root"/>: any raycast-target graphic drawn
        /// after it (later in hierarchy order), not inside it, that covers the button's centre. Such a graphic
        /// would take the tap meant for the button.
        /// </summary>
        internal static List<string> RaycastBlockers(Transform root)
        {
            var order = new List<Transform>();
            Walk(root, order);
            var graphics = root.GetComponentsInChildren<Graphic>(false);
            var buttons = root.GetComponentsInChildren<Button>(false);
            var found = new List<string>();
            var corners = new Vector3[4];
            for (var b = 0; b < buttons.Length; b++)
            {
                var button = buttons[b];
                if (!button.IsActive() || !button.interactable)
                    continue;
                var rect = (RectTransform)button.transform;
                rect.GetWorldCorners(corners);
                var centre = (corners[0] + corners[2]) * 0.5f;
                var buttonIndex = order.IndexOf(button.transform);
                for (var g = 0; g < graphics.Length; g++)
                {
                    var graphic = graphics[g];
                    if (!graphic.raycastTarget || !graphic.IsActive() || graphic.transform.IsChildOf(button.transform))
                        continue;
                    if (order.IndexOf(graphic.transform) <= buttonIndex)
                        continue;
                    graphic.rectTransform.GetWorldCorners(corners);
                    if (centre.x >= corners[0].x && centre.x <= corners[2].x && centre.y >= corners[0].y && centre.y <= corners[2].y)
                        found.Add(button.name + " is under " + graphic.name);
                }
            }

            return found;
        }

        static void Walk(Transform node, List<Transform> order)
        {
            order.Add(node);
            for (var i = 0; i < node.childCount; i++)
                Walk(node.GetChild(i), order);
        }

        MapJobsView JobsView(float height = 720f)
        {
            _root = new GameObject("JobsRoot", typeof(RectTransform), typeof(Canvas));
            ((RectTransform)_root.transform).sizeDelta = new Vector2(1280f, height);
            var view = MapJobsView.Attach((RectTransform)_root.transform);
            view.Place(8f, 40f, 14f, 16f, 44f, 1f, true);
            return view;
        }

        static MapJobsItem Job(string id)
        {
            Assert.IsTrue(MapDispatch.Jobs.TryGet(id, out var item), id);
            return item;
        }

        static Font Font()
        {
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        static Func<string, string> Copy(string code)
        {
            return key =>
            {
                for (var i = 0; i < OpsContent.Lines.Length; i++)
                {
                    var line = OpsContent.Lines[i];
                    if (line.Key != key)
                        continue;
                    return code == "tr" ? line.Turkish : code == "de" ? line.German : line.English;
                }

                return "";
            };
        }

        const string OfferId = "offer_ankara_bursa";

        static ClientBackendStatus ReadyStatus()
        {
            return new ClientBackendStatus(
                ClientBackendEnvironment.LocalEmulator,
                ClientConnectionDecision.ConnectToEmulator,
                ClientBackendPhase.Ready,
                "");
        }

        static ClientEnvironmentSettings ValidLocal()
        {
            var settings = ScriptableObject.CreateInstance<ClientEnvironmentSettings>();
            settings.Configure(
                ClientBackendEnvironment.LocalEmulator,
                ClientProtocol.DemoProjectId,
                "local-app",
                "fake-api-key",
                "127.0.0.1",
                ClientLocalEmulatorSecurity.FirestorePort,
                ClientLocalEmulatorSecurity.AuthPort,
                ClientLocalEmulatorSecurity.FunctionsOrigin,
                ClientProtocol.FunctionsRegion);
            return settings;
        }

        static Dictionary<string, object> Envelope(string serverTime, Dictionary<string, object> result)
        {
            return new Dictionary<string, object>
            {
                { "protocolVersion", 1 },
                { "serverTime", serverTime },
                { "result", result }
            };
        }

        static Dictionary<string, object> Page(params Dictionary<string, object>[] items)
        {
            return new Dictionary<string, object> { { "items", items }, { "nextCursor", null } };
        }

        static Dictionary<string, object> Offered()
        {
            return new Dictionary<string, object>
            {
                { "contractId", OfferId },
                { "status", "offered" },
                { "expired", false },
                { "originCityId", "ankara" },
                { "destinationCityId", "bursa" },
                { "routeId", "ankara-bursa" },
                { "cargoId", "lc_dev_general_freight_v1" },
                { "quantity", "1000" },
                { "unit", "kg" },
                { "reward", "1000" },
                { "currency", "LGC" },
                { "scale", 2 },
                { "expiresAt", "2099-01-01T00:00:00.000Z" },
                { "acceptedAt", null }
            };
        }

        /// <summary>The same offer as a v4 contract with its single route option (ROUTE_CHOICE_CONTRACT İ6).</summary>
        static Dictionary<string, object> OfferedWithRoute()
        {
            var offer = Offered();
            offer["routeOptions"] = new List<object>
            {
                new Dictionary<string, object>
                {
                    { "routeId", "rt-06-16-shortest" },
                    { "kind", "shortest" },
                    { "nodeIds", new List<object> { "tr-06-ankara", "tr-16-bursa" } },
                    { "edgeIds", new List<object> { "e-06-16" } },
                    { "distanceKm", 385 },
                    { "motorwayKm", 300 },
                    { "mountainPass", false },
                    { "driveMinutes", 290 },
                    { "durationMs", 232000 },
                    { "xp", 20 },
                    { "activeEventIds", new List<object>() }
                }
            };
            return offer;
        }
    }
}
