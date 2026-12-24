using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Tesis Anları on the client (Görev 10): the request and answer shapes of FACILITY_MOMENTS_CONTRACT, one key and
    /// one send per tap, the silent refusals, and no reward without a receipt. The transport is a fake: nothing leaves.
    /// </summary>
    public sealed class FacilityMomentsTests
    {
        const float Width = 844f;
        const float Height = 390f;

        sealed class Sent
        {
            public string Callable;
            public IReadOnlyDictionary<string, object> Request;
            public Action<object> Completed;
            public Action<Exception> Failed;
        }

        readonly List<Sent> _reads = new List<Sent>();
        readonly List<Sent> _commands = new List<Sent>();
        readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();
        ClientEnvironmentSettings _settings;

        [SetUp]
        public void SetUp()
        {
            _reads.Clear();
            _commands.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            for (var i = _made.Count - 1; i >= 0; i--)
            {
                if (_made[i] != null)
                    UnityEngine.Object.DestroyImmediate(_made[i]);
            }

            _made.Clear();
            ClientJobsRuntime.ResetForTests();
            ClientConnectionAuthorization.ResetForTests();
            if (_settings != null)
                UnityEngine.Object.DestroyImmediate(_settings);
            _settings = null;
        }

        // ----- Contract -----

        [Test]
        public void Parser_ReadsTheContractsRowsAndLeavesOutWhatItCannotDraw()
        {
            var rows = new List<object>
            {
                Row("fm-10", "pallet_tipped", "ramp", 1), Row("fm-11", "ufo", "gate", 0), Row("bad", "truck_at_gate", "gate", 0),
                Row("fm-12", "staff_break", "staff", 2)
            };
            Assert.IsTrue(ClientFacilityMomentParser.TryParse(ReadResult(rows), out var parsed));
            Assert.AreEqual(2, parsed.Moments.Length);
            Assert.AreEqual("fm-10", parsed.Moments[0].MomentId);
            Assert.AreEqual(ClientFacilityMomentType.PalletTipped, parsed.Moments[0].Type);
            Assert.AreEqual(1, parsed.Moments[0].AnchorIndex);
            Assert.AreEqual(ClientFacilityMomentType.StaffBreak, parsed.Moments[1].Type);
            Assert.AreEqual(20, parsed.DailyLimit);
            Assert.IsFalse(ClientFacilityMomentParser.TryParse(new Dictionary<string, object>(), out _));
        }

        [Test]
        public void Parser_NeverGivesMoreThanThree()
        {
            var rows = new List<object>();
            for (var i = 0; i < 6; i++)
                rows.Add(Row("fm-" + i, "truck_at_gate", "gate", 0));
            Assert.IsTrue(ClientFacilityMomentParser.TryParse(ReadResult(rows), out var parsed));
            Assert.AreEqual(3, parsed.Moments.Length);
        }

        [TestCase("fm-1", true)]
        [TestCase("fm-123456789012345", true)]
        [TestCase("fm-1234567890123456", false)]
        [TestCase("fm-", false)]
        [TestCase("fm-1a", false)]
        [TestCase("", false)]
        public void MomentId_FollowsTheContract(string id, bool ok)
        {
            Assert.AreEqual(ok, ClientFacilityMomentRequests.IsMomentId(id));
        }

        // ----- Sending -----

        [Test]
        public void Resolve_SendsTheRightCallableFieldsAndOneKeyOnce()
        {
            var source = Live();
            source.Refresh();
            Answer(_reads[0], ReadResult(ThreeRows()));
            Assert.AreEqual(ClientFacilityMomentCallables.GetMyFacilityMoments, _reads[0].Callable);
            Assert.AreEqual(1, _reads[0].Request.Count, "the read is exactly {protocolVersion:1}");

            FacilityMomentResult? got = null;
            Assert.IsTrue(source.Resolve("fm-1", r => got = r));
            Assert.IsFalse(source.Resolve("fm-1", r => Assert.Fail("a second send")), "one on its way");
            Assert.IsFalse(source.Resolve("fm-2", r => Assert.Fail("a second send")), "one on its way");
            Assert.AreEqual(1, _commands.Count);

            var sent = _commands[0];
            Assert.AreEqual("resolveFacilityMoment", sent.Callable);
            Assert.AreEqual(3, sent.Request.Count);
            Assert.AreEqual(1, Convert.ToInt32(sent.Request["protocolVersion"]));
            Assert.IsTrue(ClientValue.IsSafeIdempotencyKey((string)sent.Request["idempotencyKey"]));
            Assert.IsTrue(ClientValue.TryMap(sent.Request["payload"], out var payload));
            Assert.AreEqual(1, payload.Count);
            Assert.AreEqual("fm-1", payload["momentId"]);
            Assert.IsNull(got, "no reward before the answer");

            Answer(sent, Receipt("fm-1", "15000", 5));
            Assert.AreEqual(FacilityMomentOutcome.Resolved, got.Value.Outcome);
            Assert.AreEqual("15000", got.Value.Reward.RewardMinor);
            Assert.AreEqual(5, got.Value.Reward.RewardXp);
            Assert.AreEqual(2, source.Moments.Count);
            Assert.AreEqual(2, _reads.Count, "read once more after the answer");
            Assert.AreEqual(1, _commands.Count);
        }

        [Test]
        public void ASolvedMoment_AnOldReadStillLists_DoesNotComeBack()
        {
            var source = LoadedLive();
            source.Resolve("fm-1", null);
            Answer(_commands[0], Receipt("fm-1", "15000", 5));
            Answer(_reads[1], ReadResult(ThreeRows()));
            Assert.AreEqual(2, source.Moments.Count);
        }

        [TestCase("MOMENT_NOT_ACTIVE", 2)]
        [TestCase("MOMENT_ALREADY_RESOLVED", 2)]
        [TestCase("MOMENT_DAILY_LIMIT", 0)]
        public void Refusals_TakeTheMarkAwayWithoutAWord(string code, int left)
        {
            var source = LoadedLive();
            var view = View(source);
            view.OnTap(Centre(view, ClientFacilityMomentType.PalletTipped));
            _commands[0].Failed(new ClientCommandException(code));
            view.Tick(0.02f);

            Assert.AreEqual(left, source.Moments.Count);
            Assert.AreEqual(left, view.MarksShown);
            Assert.AreEqual("", view.NoteKey);
            Assert.AreEqual(0, view.RewardsShown);
            Assert.AreEqual(1, _commands.Count);
        }

        [Test]
        public void LostConnection_ShowsNoRewardAndSendsNothingAgain()
        {
            var source = LoadedLive();
            var view = View(source);
            view.OnTap(Centre(view, ClientFacilityMomentType.PalletTipped));
            _commands[0].Failed(new TimeoutException());
            for (var i = 0; i < 200; i++)
                view.Tick(0.05f);

            Assert.AreEqual(1, _commands.Count, "never sent again on its own");
            Assert.AreEqual(0, view.RewardsShown);
            Assert.AreEqual(3, view.MarksShown, "the mark stays");
            Assert.AreEqual(0f, view.LiftOf("fm-1"), 0.001f, "the pallet lies down again");
        }

        [Test]
        public void LostConnection_SaysSo_AndTheHoldSaysItsOwn()
        {
            var source = LoadedLive();
            var view = View(source);
            view.OnTap(Centre(view, ClientFacilityMomentType.PalletTipped));
            _commands[0].Failed(new TimeoutException());
            Assert.AreEqual(OpsContent.FacilityMomentUnconfirmed, view.NoteKey);
            view.Tick(0.02f);
            view.OnTap(Centre(view, ClientFacilityMomentType.PalletTipped));
            _commands[1].Failed(new ClientCommandException("LIVE_HOLD"));
            Assert.AreEqual(OpsContent.ErrorLiveHold, view.NoteKey);
            Assert.AreNotEqual(_commands[0].Request["idempotencyKey"], _commands[1].Request["idempotencyKey"], "each tap is its own intent");
            Assert.AreEqual(0, view.RewardsShown);
        }

        [Test]
        public void AReceiptForAnotherMoment_PaysNothingOnScreen()
        {
            var source = LoadedLive();
            FacilityMomentResult? got = null;
            source.Resolve("fm-1", r => got = r);
            Answer(_commands[0], Receipt("fm-2", "15000", 5));
            Assert.AreEqual(FacilityMomentOutcome.Unconfirmed, got.Value.Outcome);
        }

        [Test]
        public void TheRealInvoker_StaysClosedWithoutTheLocalEmulatorApproval()
        {
            Exception failure = null;
            ClientFacilityMomentFunctionsInvoker.Command(
                ClientFacilityMomentCallables.ResolveFacilityMoment,
                ClientFacilityMomentRequests.ResolveRequest(ClientValue.NewIdempotencyKey(), "fm-1"),
                r => Assert.Fail("sent"), e => failure = e);
            Assert.AreEqual("LIVE_HOLD", ((ClientCommandException)failure).DetailsCode);
        }

        // ----- The marks -----

        [Test]
        public void Demo_ShowsThreeMarksWithTheirIcons_AndSendsNothing()
        {
            var view = View(new FacilityMomentsDemo(ClientServerClock.UtcNow));
            Assert.AreEqual(3, view.MarksShown);
            Assert.IsTrue(view.TryGetMark(ClientFacilityMomentType.PalletTipped, out _, out _, out var pallet));
            Assert.IsTrue(view.TryGetMark(ClientFacilityMomentType.TruckAtGate, out _, out _, out var truck));
            Assert.IsTrue(view.TryGetMark(ClientFacilityMomentType.StaffBreak, out _, out _, out var coffee));
            Assert.AreEqual(UiIcons.StaffWorker, pallet);
            Assert.AreEqual(UiIcons.Truck, truck);
            Assert.AreEqual(UiIcons.StaffBreak, coffee);

            view.OnTap(Centre(view, ClientFacilityMomentType.PalletTipped));
            Assert.AreEqual(1, view.RewardsShown);
            StringAssert.Contains("150", view.RewardText);
            Assert.AreEqual(0, _commands.Count);
            Assert.AreEqual(0, _reads.Count);
        }

        [Test]
        public void Marks_AreTouchable_InsideTheFrame_AndApart()
        {
            var view = View(new FacilityMomentsDemo(ClientServerClock.UtcNow));
            var frame = FacilityHudLayout.Evaluate(Width, Height, new Rect(0f, 0f, Width, Height)).Frame;
            var types = new[] { ClientFacilityMomentType.PalletTipped, ClientFacilityMomentType.TruckAtGate, ClientFacilityMomentType.StaffBreak };
            var seen = new List<Rect>();
            for (var i = 0; i < types.Length; i++)
            {
                Assert.IsTrue(view.TryGetMark(types[i], out var screen, out var touch, out _));
                Assert.GreaterOrEqual(touch.width, 44f);
                Assert.GreaterOrEqual(touch.height, 44f);
                Assert.IsTrue(frame.Contains(touch.min) && frame.Contains(touch.max), types[i] + " keeps between the bars");
                for (var k = 0; k < seen.Count; k++)
                    Assert.IsFalse(seen[k].Overlaps(screen));
                seen.Add(screen);
            }
        }

        /// <summary>A moment gives no Company Score, so no score mark flies: the XP goes to the level slot as words.</summary>
        [Test]
        public void Reward_FliesTheXpAsWords_NeverTheScoresCup()
        {
            var view = View(new FacilityMomentsDemo(ClientServerClock.UtcNow));
            var level = new GameObject(LogistiCore.Map.MapTopHud.LevelRootName, typeof(RectTransform));
            level.transform.SetParent(view.transform.parent, false);
            var preferences = new MemoryPreferences();
            preferences.Write((int)FacilityEffectsQuality.High);
            view.EffectsSettings = new FacilityEffectsSettings(preferences, new FacilityDeviceCapability(8192, 8, 50));
            view.OnTap(Centre(view, ClientFacilityMomentType.PalletTipped));
            Assert.AreEqual("+5 XP", view.FlyingXp);
            var fly = RewardFly.For(view);
            for (var i = 0; i < fly.PieceCount; i++)
                Assert.IsTrue(fly.PieceIsMoney(i));
            for (var i = 0; i < 20; i++)
                view.Tick(0.05f);
            Assert.AreEqual("", view.FlyingXp);
        }

        [Test]
        public void WaitingTruck_HasItsMarkOnIt_AndStandsOutsideTheParkedOnes()
        {
            var view = View(new FacilityMomentsDemo(ClientServerClock.UtcNow));
            Assert.IsTrue(view.TryGetMark(ClientFacilityMomentType.TruckAtGate, out var screen, out _, out _));
            var camera = ((GameObject)_made[0]).GetComponent<Camera>();
            var at = camera.WorldToViewportPoint(FacilityMomentView.TruckSpot(0) + Vector3.up * 2.1f);
            Assert.IsTrue(screen.Contains(new Vector2(at.x * Width, at.y * Height)), "the mark sits on the truck");
            Assert.Less(
                FacilityMomentView.TruckSpot(0).x + 1.25f,
                FacilityPlotLayout.DefaultOrigin.x + FacilityV3Layout.Waiting(1).X * FacilityV3Layout.CellMeters);
        }

        /// <summary>
        /// With a truck on every dock and in every waiting place a tipped pallet still lies in the open, and its mark stands
        /// beside it, on no truck (24 December: it lay between two ramps with its mark on the docked trailer).
        /// </summary>
        [Test]
        public void TippedPallet_AndItsMark_AreClearOfEveryTruck()
        {
            var routes = new FacilityYardRoutes(FacilityPlotLayout.Default);
            var view = View(new FacilityMomentsDemo(ClientServerClock.UtcNow));
            var camera = ((GameObject)_made[0]).GetComponent<Camera>();
            var spot = FacilityMomentView.PalletSpot(0);
            foreach (var screen in new[] { new Vector2(844f, 390f), new Vector2(1920f, 1080f) })
            {
                for (var ramps = FacilityV3Layout.FixedRamps; ramps <= FacilityV3Layout.MaxRamps; ramps++)
                {
                    var what = ramps + " ramps at " + screen;
                    var safe = new Rect(0f, 0f, screen.x, screen.y);
                    Assert.IsTrue(FacilityOpeningView.TryEvaluate(screen.x, screen.y, safe, ramps, routes, FacilityCameraRig.DefaultPitch, FacilityCameraRig.DefaultYaw, out var focus, out var size), what);
                    camera.orthographicSize = size;
                    camera.aspect = screen.x / screen.y;
                    camera.transform.rotation = Quaternion.Euler(FacilityCameraRig.DefaultPitch, FacilityCameraRig.DefaultYaw, 0f);
                    camera.transform.position = new Vector3(focus.x, 0f, focus.y) - camera.transform.forward * 150f;
                    view.Apply(screen.x, screen.y, safe);
                    view.Tick(0.02f);

                    var right = camera.transform.right;
                    for (var side = 0f; side <= 1f; side += 0.25f)
                    {
                        for (var height = 0.1f; height <= 1.6f; height += 0.5f)
                        {
                            var ray = new Ray(spot - right * (FacilityMomentView.PalletReach * side) + Vector3.up * height, -camera.transform.forward);
                            Assert.IsFalse(HitsATruck(routes, ramps, ray), what + ": the pallet is hidden at " + ray.origin);
                        }
                    }

                    Assert.IsTrue(view.TryGetMark(ClientFacilityMomentType.PalletTipped, out var mark, out var touch, out _), what);
                    Assert.GreaterOrEqual(touch.width, 44f * screen.y / 390f, what + ": touch area");
                    Assert.GreaterOrEqual(touch.height, 44f * screen.y / 390f, what + ": touch area");
                    var foot = camera.WorldToViewportPoint(spot);
                    var pixels = screen.y / (2f * size);
                    Assert.LessOrEqual(mark.xMax, foot.x * screen.x - FacilityMomentView.PalletReach * pixels, what + ": the mark is left of the pallet, not on it");
                    Assert.LessOrEqual(foot.x * screen.x - mark.xMax, 6f * pixels, what + ": and next to it");
                    // The employee stands before the building's corner here, where the pallet's mark takes the place above them.
                    Assert.IsTrue(view.TryGetMark(ClientFacilityMomentType.StaffBreak, out var coffee, out _, out _), what);
                    var origin = FacilityPlotLayout.DefaultOrigin;
                    for (var height = 0f; height <= 2f; height += 0.5f)
                    {
                        var body = camera.WorldToViewportPoint(new Vector3(origin.x + 35f, origin.y + height, origin.z - 19.3f));
                        Assert.IsFalse(coffee.Contains(new Vector2(body.x * screen.x, body.y * screen.y)), what + ": the coffee mark hides its employee");
                    }

                    for (var a = 0; a < 16; a++)
                    {
                        var angle = a * Mathf.PI / 8f;
                        var edge = mark.center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (mark.width * 0.5f);
                        var ray = camera.ViewportPointToRay(new Vector3(edge.x / screen.x, edge.y / screen.y, 0f));
                        Assert.IsFalse(HitsATruck(routes, ramps, ray), what + ": the mark is on a truck at " + edge);
                    }
                }
            }
        }

        static bool HitsATruck(FacilityYardRoutes routes, int ramps, Ray ray)
        {
            for (var i = 0; i < ramps * 2; i++)
            {
                var root = i < ramps ? routes.Docked(i) : routes.Waiting(i - ramps);
                // The truck's rear is north of its root, its cab south.
                var middle = root + new Vector3(0f, 2f, (FacilityYardRoutes.RearOverhang - FacilityYardRoutes.FrontOverhang) * 0.5f);
                var truck = new Bounds(middle, new Vector3(FacilityYardRoutes.HalfWidth * 2f, 4f, FacilityYardRoutes.RearOverhang + FacilityYardRoutes.FrontOverhang));
                if (truck.IntersectRay(ray))
                    return true;
            }

            return false;
        }

        [Test]
        public void Marks_KeepClearOfASurface()
        {
            var view = View(new FacilityMomentsDemo(ClientServerClock.UtcNow));
            view.TryGetMark(ClientFacilityMomentType.PalletTipped, out var before, out _, out _);
            var surface = new Rect(before.x - 5f, before.y - 5f, before.width + 10f, before.height + 10f);
            view.SetSurroundings(new[] { surface }, 1, false);
            view.Tick(0.02f);
            if (view.TryGetMark(ClientFacilityMomentType.PalletTipped, out var after, out _, out _))
                Assert.IsFalse(after.Overlaps(surface));
        }

        [Test]
        public void AMarkUnderAnOpenCard_WaitsHidden_AndTheOthersStayWhereTheyAre()
        {
            var view = View(new FacilityMomentsDemo(ClientServerClock.UtcNow));
            Assert.IsTrue(view.TryGetMark(ClientFacilityMomentType.PalletTipped, out var pallet, out _, out _));
            Assert.IsTrue(view.TryGetMark(ClientFacilityMomentType.TruckAtGate, out var truck, out _, out _));
            var shown = view.MarksShown;
            var card = new Rect(pallet.center.x - 4f, pallet.center.y - 4f, 8f, 8f);
            view.SetSurroundings(null, 0, false, card);
            view.Tick(0f);
            Assert.AreEqual(shown - 1, view.MarksShown, "it does not wander off over a truck");
            Assert.IsFalse(view.BeginDrag(pallet.center));
            Assert.IsTrue(view.TryGetMark(ClientFacilityMomentType.TruckAtGate, out var still, out _, out _));
            Assert.AreEqual(truck.x, still.x, 0.01f);
            view.SetSurroundings(null, 0, false);
            view.Tick(0f);
            Assert.AreEqual(shown, view.MarksShown, "back when the card closes");
        }

        [Test]
        public void BuildMode_HidesTheMarksAndTakesNoTouch()
        {
            var source = LoadedLive();
            var view = View(source);
            var at = Centre(view, ClientFacilityMomentType.PalletTipped);
            view.SetSurroundings(null, 0, true);
            view.Tick(0.02f);
            Assert.AreEqual(0, view.MarksShown);
            view.OnTap(at);
            Assert.IsFalse(view.BeginDrag(at));
            Assert.AreEqual(0, _commands.Count);
        }

        [Test]
        public void DoubleTap_SendsOnce_AndTheRewardWaitsForTheReceipt()
        {
            var view = View(LoadedLive());
            var at = Centre(view, ClientFacilityMomentType.PalletTipped);
            view.OnTap(at);
            view.OnTap(at);
            view.Tick(0.02f);
            view.OnTap(at);
            Assert.AreEqual(1, _commands.Count);
            Assert.AreEqual(0, view.RewardsShown);
            Assert.AreEqual("", view.RewardText);
            Answer(_commands[0], Receipt("fm-1", "7700", 9));
            Assert.AreEqual(1, view.RewardsShown);
            StringAssert.Contains("77", view.RewardText, "the amount is the receipt's, not the client's");
        }

        [Test]
        public void Pallet_HalfTheWaySolves_LessFallsBack()
        {
            var view = View(LoadedLive());
            var at = Centre(view, ClientFacilityMomentType.PalletTipped);
            Assert.IsTrue(view.BeginDrag(at));
            view.Drag(at + new Vector2(0f, FacilityMomentView.LiftPoints * 0.4f));
            Assert.AreEqual(0.4f, view.LiftOf("fm-1"), 0.02f);
            view.EndDrag(at);
            for (var i = 0; i < 20; i++)
                view.Tick(0.05f);
            Assert.AreEqual(0f, view.LiftOf("fm-1"), 0.001f);
            Assert.AreEqual(0, _commands.Count);

            Assert.IsTrue(view.BeginDrag(at));
            view.Drag(at + new Vector2(0f, FacilityMomentView.LiftPoints * 0.52f));
            view.Drag(at + new Vector2(0f, FacilityMomentView.LiftPoints * 0.9f));
            view.EndDrag(at);
            Assert.AreEqual(1, _commands.Count);
        }

        [Test]
        public void ADragElsewhere_StaysTheCameras()
        {
            var view = View(LoadedLive());
            Assert.IsFalse(view.BeginDrag(Centre(view, ClientFacilityMomentType.StaffBreak)), "only the pallet is lifted");
        }

        [Test]
        public void AMomentWhoseTimeIsUp_GoesAway()
        {
            var view = View(new FacilityMomentsDemo(ClientServerClock.UtcNow.AddHours(-1)));
            view.Tick(0.02f);
            Assert.AreEqual(0, view.MarksShown);
        }

        [Test]
        public void Animations_EndInsideASecond()
        {
            Assert.Less(FacilityMomentView.LiftSeconds, 1f);
            Assert.Less(FacilityMomentView.LeaveSeconds, 1f);
            Assert.Less(FacilityMomentView.RewardSeconds, 1f);
        }

        [Test]
        public void Tick_AllocatesNothing()
        {
            var view = View(new FacilityMomentsDemo(ClientServerClock.UtcNow));
            for (var i = 0; i < 5; i++)
                view.Tick(0.01f);
            Assert.That(() => { view.Tick(0.01f); }, UnityEngine.TestTools.Constraints.ConstraintExtensions.AllocatingGCMemory(Is.Not));
        }

        [Test]
        public void Workers_StandWhileTheyWait_AndWalkOnFromThere()
        {
            var workers = Workers(out var walkers);
            workers.Tick(0.1f);
            Assert.IsTrue(workers.TryGetPosition(0, out var stood));
            var other = walkers[1].position;
            workers.SetWaiting(0, true);
            for (var i = 0; i < 20; i++)
                workers.Tick(0.1f);
            workers.TryGetPosition(0, out var still);
            Assert.AreEqual(stood.x, still.x, 0.001f);
            Assert.AreEqual(stood.z, still.z, 0.001f);
            Assert.Greater(Vector3.Distance(other, walkers[1].position), 0.05f, "the others keep walking");

            workers.SetWaiting(0, false);
            workers.Tick(0.1f);
            workers.TryGetPosition(0, out var next);
            Assert.Less(Vector3.Distance(still, next), 0.6f, "it walks on from where it stood, no jump");
        }

        /// <summary>The staff read may come after the break moment: the employee then still stops, and the mark goes to them.</summary>
        [Test]
        public void ABreak_FindsItsEmployee_OnceTheStaffIsKnown()
        {
            var view = View(new FacilityMomentsDemo(ClientServerClock.UtcNow));
            var camera = ((GameObject)_made[0]).GetComponent<Camera>();
            var workers = Workers(out var walkers);
            var hired = 0;
            workers.BindHiredCount(() => hired);
            view.BindScene(camera, null, workers, null);
            view.Tick(0.02f);
            Assert.IsFalse(workers.IsWaiting(0), "nobody is known yet");

            hired = 1;
            workers.Tick(FacilityWorkers.CountPollSeconds + 0.1f);
            view.Tick(0.02f);
            Assert.IsTrue(workers.IsWaiting(0), "the employee stops for the break");
            view.Tick(0.02f);
            Assert.IsTrue(view.TryGetMark(ClientFacilityMomentType.StaffBreak, out var mark, out _, out _));
            var at = camera.WorldToViewportPoint(walkers[0].position);
            Assert.AreEqual(at.x * Width, mark.center.x, mark.width * 1.5f, "the mark is by the employee");
        }

        // ----- Help -----

        FacilityWorkers Workers(out Transform[] walkers)
        {
            var root = new GameObject("Workers");
            _made.Add(root);
            walkers = new Transform[2];
            for (var i = 0; i < walkers.Length; i++)
            {
                walkers[i] = new GameObject("Worker" + i).transform;
                walkers[i].SetParent(root.transform, false);
            }

            var workers = root.AddComponent<FacilityWorkers>();
            var serialized = new UnityEditor.SerializedObject(workers);
            var list = serialized.FindProperty("workers");
            list.arraySize = walkers.Length;
            for (var i = 0; i < walkers.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = walkers[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return workers;
        }

        sealed class MemoryPreferences : IFacilityEffectsPreferences
        {
            public bool Has;
            public int Value;

            public bool TryRead(out int value)
            {
                value = Value;
                return Has;
            }

            public void Write(int value)
            {
                Has = true;
                Value = value;
            }

            public void Clear()
            {
                Has = false;
            }
        }

        FacilityMomentView View(IFacilityMomentsSource source)
        {
            var eye = new GameObject("MomentsCamera");
            _made.Add(eye);
            var camera = eye.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 45f;
            camera.aspect = Width / Height;
            // From above over the middle of the yard: the three things all fall inside the frame.
            var middle = FacilityMomentView.PalletSpot(0);
            eye.transform.position = middle + new Vector3(0f, 80f, 0f);
            eye.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            var root = new GameObject("MomentsCanvas", typeof(RectTransform), typeof(Canvas));
            _made.Add(root);
            var view = FacilityMomentView.Attach((RectTransform)root.transform);
            view.BindScene(camera, null, null, null);
            view.Apply(Width, Height, new Rect(0f, 0f, Width, Height));
            view.Bind(source);
            view.Tick(0.02f);
            return view;
        }

        static Vector2 Centre(FacilityMomentView view, ClientFacilityMomentType type)
        {
            Assert.IsTrue(view.TryGetMark(type, out var screen, out _, out _), type + " shows");
            return screen.center;
        }

        FacilityMomentsSource LoadedLive()
        {
            var source = Live();
            source.Refresh();
            Answer(_reads[0], ReadResult(ThreeRows()));
            Assert.AreEqual(3, source.Moments.Count);
            return source;
        }

        FacilityMomentsSource Live()
        {
            _settings = ScriptableObject.CreateInstance<ClientEnvironmentSettings>();
            _settings.Configure(
                ClientBackendEnvironment.LocalEmulator, ClientProtocol.DemoProjectId, "local-app", "fake-api-key", "127.0.0.1",
                ClientLocalEmulatorSecurity.FirestorePort, ClientLocalEmulatorSecurity.AuthPort,
                ClientLocalEmulatorSecurity.FunctionsOrigin, ClientProtocol.FunctionsRegion);
            var status = new ClientBackendStatus(
                ClientBackendEnvironment.LocalEmulator, ClientConnectionDecision.ConnectToEmulator, ClientBackendPhase.Ready, "");
            ClientJobsRuntime.BindForTests(status, new ClientReadSession(), _settings);
            ClientConnectionAuthorization.ApproveForTests();
            var session = new ClientFacilityMomentSession();
            session.SetInvokers(
                (name, request, ok, fail) => _reads.Add(new Sent { Callable = name, Request = request, Completed = ok, Failed = fail }),
                (name, request, ok, fail) => _commands.Add(new Sent { Callable = name, Request = request, Completed = ok, Failed = fail }));
            return new FacilityMomentsSource(session, () => status, () => true);
        }

        static void Answer(Sent sent, object result)
        {
            sent.Completed(new Dictionary<string, object>
            {
                { "protocolVersion", 1L }, { "serverTime", DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ") }, { "result", result }
            });
        }

        static List<object> ThreeRows()
        {
            return new List<object>
            {
                Row("fm-1", "pallet_tipped", "ramp", 0), Row("fm-2", "truck_at_gate", "gate", 0), Row("fm-3", "staff_break", "staff", 0)
            };
        }

        static Dictionary<string, object> Row(string id, string type, string anchor, long index)
        {
            var now = DateTime.UtcNow;
            return new Dictionary<string, object>
            {
                { "momentId", id }, { "type", type },
                { "anchor", new Dictionary<string, object> { { "kind", anchor }, { "index", index } } },
                { "startsAt", now.AddMinutes(-1).ToString("yyyy-MM-ddTHH:mm:ss.fffZ") },
                { "endsAt", now.AddMinutes(20).ToString("yyyy-MM-ddTHH:mm:ss.fffZ") },
                { "rewardMinor", "10000" }, { "rewardXp", 3L }, { "currency", "LGC" }, { "scale", 2L }
            };
        }

        static Dictionary<string, object> ReadResult(List<object> rows)
        {
            return new Dictionary<string, object>
            {
                { "dayKey", "2026-12-22" }, { "resolvedToday", 0L }, { "dailyLimit", 20L }, { "moments", rows }
            };
        }

        static Dictionary<string, object> Receipt(string id, string minor, long xp)
        {
            return new Dictionary<string, object>
            {
                { "momentId", id }, { "type", "pallet_tipped" }, { "status", "resolved" }, { "rewardMinor", minor },
                { "rewardXp", xp }, { "currency", "LGC" }, { "scale", 2L }, { "xp", 40L }, { "level", 2L }, { "resolvedToday", 1L }
            };
        }
    }
}
