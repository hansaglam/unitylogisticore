using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// A truck's road moment (ROAD_MOMENTS_CONTRACT): read as sent, asked only while the server takes an answer, one tap
    /// one command with only the two ids, a lost answer decided by the deliveries and never sent again by itself, and a
    /// strip whose words are whole in every language on every screen.
    /// </summary>
    public sealed class MapRoadMomentTests
    {
        const string Id = "d-moment";
        static readonly DateTime Now = new DateTime(2026, 12, 26, 9, 0, 0, DateTimeKind.Utc);
        static readonly Vector2[] Screens = { new Vector2(844f, 390f), new Vector2(1920f, 1080f), new Vector2(852f, 393f) };

        readonly List<IReadOnlyDictionary<string, object>> _sent = new List<IReadOnlyDictionary<string, object>>();
        readonly List<ClientRoadMomentAnswer> _answered = new List<ClientRoadMomentAnswer>();
        Action<object> _reply;
        Action<Exception> _fail;
        Dictionary<string, object> _moment;
        int _reads;
        int _missed;
        ClientEnvironmentSettings _settings;
        Func<string, string> _resolve;
        GameObject _root;
        MapRoadMomentStrip _strip;

        [SetUp]
        public void SetUp()
        {
            FirebaseClient.ResetForTests();
            ClientConnectionAuthorization.ResetForTests();
            ClientJobsRuntime.ResetForTests();
            MapDispatch.ResetForTests();
            MapRoadDeliveryStore.ClearOverride();
            ClientConnectionAuthorization.ApproveForTests();
            ClientServerClock.DeviceUtc = () => Now;
            _resolve = MapDispatchCard.Resolve;
            _sent.Clear();
            _answered.Clear();
            _reply = null;
            _fail = null;
            _reads = _missed = 0;
            _moment = Open("flat_tire", Choice("change", 30000, "18000", 2), Choice("roadside", -25000, "-12000", 0));
            Say(LocaleCodes.Turkish);
        }

        [TearDown]
        public void TearDown()
        {
            Drop();
            MapDispatchDemo.End();
            MapDispatchDemo.UseClockForTests(null);
            MapDispatchDemo.MomentTurnForTests = -1;
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            MapRoadDeliveryStore.ClearOverride();
            ClientJobsRuntime.ResetForTests();
            ClientConnectionAuthorization.ResetForTests();
            ClientServerClock.ResetForTests();
            FirebaseClient.ResetForTests();
            if (_settings != null)
                Object.DestroyImmediate(_settings);
            MapDispatchCard.Resolve = _resolve;
            LocaleService.TrySelect(LocaleCodes.English);
        }

        internal static void Say(string code)
        {
            LocaleService.TrySelect(code);
            MapDispatchCard.Resolve = key =>
            {
                for (var i = 0; i < OpsContent.Lines.Length; i++)
                {
                    var line = OpsContent.Lines[i];
                    if (line.Key == key)
                        return code == LocaleCodes.Turkish ? line.Turkish : code == LocaleCodes.German ? line.German : line.English;
                }

                if (key == MapContent.PlaceBoluDagi)
                    return "Bolu Dağı";
                foreach (var city in MapCities.All)
                {
                    if (MapContent.CityKey(city.Id) == key)
                        return MapCities.Name(city, code);
                }

                return "";
            };
        }

        static Dictionary<string, object> Map(params object[] pairs)
        {
            var map = new Dictionary<string, object>();
            for (var i = 0; i < pairs.Length; i += 2)
                map[(string)pairs[i]] = pairs[i + 1];
            return map;
        }

        static Dictionary<string, object> Choice(string id, int extraMs, string minor, int xp)
        {
            return Map("choiceId", id, "extraMs", extraMs, "rewardMinor", minor, "rewardXp", xp);
        }

        static Dictionary<string, object> Open(string type, params Dictionary<string, object>[] choices)
        {
            return Map("policy", "road_moments_v2", "type", type, "opensAt", "2026-12-26T08:59:00.000Z", "closesAt", "2026-12-26T09:02:00.000Z",
                "currency", "LGC", "scale", 2, "choices", choices.Cast<object>().ToArray());
        }

        static Dictionary<string, object> Answered(string choice, int extraMs, string minor, int xp)
        {
            return Map("policy", "road_moments_v2", "type", "flat_tire", "opensAt", "2026-12-26T08:59:00.000Z", "currency", "LGC", "scale", 2,
                "answer", Map("choiceId", choice, "answeredAt", "2026-12-26T09:00:00.000Z", "extraMs", extraMs, "rewardMinor", minor, "rewardXp", xp));
        }

        static Dictionary<string, object> Receipt(string choice, int extraMs, string minor, int xp)
        {
            return Map("deliveryId", Id, "type", "flat_tire", "choiceId", choice, "answeredAt", "2026-12-26T09:00:00.000Z", "extraMs", extraMs,
                "rewardMinor", minor, "rewardXp", xp, "currency", "LGC", "scale", 2);
        }

        static Dictionary<string, object> Envelope(object result)
        {
            return Map("protocolVersion", 1, "serverTime", "2026-12-26T09:00:00.000Z", "result", result);
        }

        static ClientBackendStatus Ready() => new ClientBackendStatus(
            ClientBackendEnvironment.LocalEmulator, ClientConnectionDecision.ConnectToEmulator, ClientBackendPhase.Ready, "");

        Dictionary<string, object> Row()
        {
            return Map("deliveryId", Id, "contractId", "c1", "status", "active", "originCityId", "tr-06-ankara", "destinationCityId", "tr-77-yalova",
                "routeId", "route_a", "cargoId", "lc_dev_general_freight_v1", "assets", new object[] { Map("assetId", "truck_1", "kind", "truck") },
                "startedAt", "2026-12-26T08:58:00.000Z", "expectedArrivalAt", "2026-12-26T09:05:00.000Z",
                "arrivalReady", false, "completedAt", null, "reward", "300000", "currency", "LGC", "scale", 2, "roadMoment", _moment);
        }

        void SignIn()
        {
            var reads = new ClientReadSession();
            reads.SetAsyncInvoker((name, payload, ok, fail) =>
            {
                Assert.AreEqual(ClientCallableCatalog.GetMyDeliveries, name);
                _reads++;
                ok(Envelope(Map("items", new object[] { Row() }, "nextCursor", null)));
            });
            var commands = new ClientCommandSession();
            commands.SetAsyncInvoker((name, request, ok, fail) =>
            {
                Assert.AreEqual("resolveRoadMoment", name);
                _sent.Add(request);
                _reply = ok;
                _fail = fail;
            });
            _settings = ScriptableObject.CreateInstance<ClientEnvironmentSettings>();
            _settings.Configure(
                ClientBackendEnvironment.LocalEmulator, ClientProtocol.DemoProjectId, "local-app", "fake-api-key", "127.0.0.1",
                ClientLocalEmulatorSecurity.FirestorePort, ClientLocalEmulatorSecurity.AuthPort,
                ClientLocalEmulatorSecurity.FunctionsOrigin, ClientProtocol.FunctionsRegion);
            ClientJobsRuntime.BindForTests(Ready(), reads, _settings);
            MapRoadDeliveriesRead.HandleAuth("uid-a", Ready(), reads);
            MapRoadMoments.HandleAuth("uid-a", Ready(), commands);
            MapRoadMoments.Answered += (moment, answer) =>
            {
                Assert.AreEqual(Id, moment.DeliveryId);
                _answered.Add(answer);
            };
            MapRoadMoments.Missed += moment => _missed++;
        }

        // --- reading ----------------------------------------------------------------------------------------------

        [Test]
        public void TheRow_IsReadAsSent_AndAnythingElseIsNoMoment()
        {
            var lucky = Choice("overtake", -25000, "0", 0);
            lucky["luckPct"] = 60;
            lucky["otherwiseMs"] = 15000;
            lucky["otherwiseMinor"] = "-9000";
            var moment = ClientRoadMomentParser.Parse(Open("convoy", Choice("join", 15000, "16000", 4), lucky));
            Assert.AreEqual(ClientRoadMomentType.Convoy, moment.Type);
            Assert.AreEqual(2, moment.Choices.Length);
            Assert.AreEqual(16000, moment.Choices[0].RewardMinor);
            Assert.IsFalse(moment.Choices[0].HasLuck);
            Assert.IsTrue(moment.Choices[1].HasLuck);
            Assert.AreEqual(15000, moment.Choices[1].OtherwiseMs);
            Assert.AreEqual(-9000, moment.Choices[1].OtherwiseMinor);
            Assert.IsTrue(moment.IsOpen(Now));
            Assert.IsFalse(moment.IsOpen(Now.AddMinutes(-2)), "it has not happened yet");
            Assert.IsFalse(moment.IsOpen(Now.AddMinutes(2)), "it is over");

            var said = ClientRoadMomentParser.Parse(Answered("roadside", -25000, "-12000", 0));
            Assert.IsTrue(said.Answer.Present);
            Assert.AreEqual(-12000, said.Answer.RewardMinor);
            Assert.IsFalse(said.IsOpen(Now));

            lucky.Remove("otherwiseMinor");
            Assert.IsNull(ClientRoadMomentParser.Parse(Open("convoy", Choice("join", 15000, "16000", 4), lucky)), "a chance says both ways it can go");
            Assert.IsNull(ClientRoadMomentParser.Parse(null));
            Assert.IsNull(ClientRoadMomentParser.Parse(Open("meteor", Choice("a1", 0, "0", 0), Choice("bb", 0, "0", 0))), "a kind this version does not know");
            Assert.IsNull(ClientRoadMomentParser.Parse(Open("convoy", Choice("join", 0, "0", 0))), "one choice is no choice");
            Assert.IsNull(ClientRoadMomentParser.Parse(Open("convoy", Choice("join", 0, "1.5", 0), Choice("pass", 0, "0", 0))), "money is whole minor units");
            Assert.IsNull(ClientRoadMomentParser.Parse(Open("convoy", Choice("JOIN!", 0, "0", 0), Choice("pass", 0, "0", 0))));
        }

        // --- answering --------------------------------------------------------------------------------------------

        [Test]
        public void OneTap_SendsOneCommandWithOnlyTheTwoIds_AndTheServersWordCounts()
        {
            SignIn();
            Assert.IsTrue(MapRoadMoments.TryFind(MapDispatch.Road, Now, out var moment));
            Assert.AreEqual(Id, moment.DeliveryId);
            Assert.IsFalse(MapRoadMoments.TryAnswer(Id, "sing"), "only a choice the server offers");
            Assert.IsTrue(MapRoadMoments.TryAnswer(Id, "change"));
            Assert.AreEqual("change", MapRoadMoments.SendingChoice(Id));
            Assert.IsFalse(MapRoadMoments.TryAnswer(Id, "roadside"), "a second tap while it is on its way");
            Assert.AreEqual(1, _sent.Count);
            var payload = (IReadOnlyDictionary<string, object>)_sent[0]["payload"];
            CollectionAssert.AreEquivalent(new[] { "deliveryId", "choiceId" }, payload.Keys);
            Assert.AreEqual(0, _answered.Count, "nothing is shown before the server answers");

            _reply(Envelope(Receipt("change", 30000, "17000", 2)));
            Assert.AreEqual(1, _answered.Count);
            Assert.AreEqual(17000, _answered[0].RewardMinor, "the receipt's amount, not the offer's");
            Assert.IsFalse(MapRoadMoments.TryFind(MapDispatch.Road, Now, out _), "gone although the old read still offers it");
            Assert.IsFalse(MapRoadMoments.TryAnswer(Id, "change"));
            Assert.AreEqual(1, _sent.Count);
        }

        [Test]
        public void ALostAnswer_IsDecidedByTheDeliveries_AndNeverSentAgainByItself()
        {
            SignIn();
            var reads = _reads;
            MapRoadMoments.TryAnswer(Id, "change");
            _moment = Answered("change", 30000, "18000", 2);
            _fail(new TimeoutException());
            Assert.AreEqual(reads + 1, _reads);
            Assert.AreEqual(1, _answered.Count, "the delivery says it was taken");
            Assert.AreEqual(1, _sent.Count);
        }

        [Test]
        public void AnAnswerTheServerNeverGot_SaysSo_AndThePlayersNextTapCarriesTheSameKey()
        {
            SignIn();
            MapRoadMoments.TryAnswer(Id, "change");
            _fail(new TimeoutException());
            Assert.AreEqual(0, _answered.Count);
            Assert.AreEqual(1, _sent.Count);
            Assert.AreEqual(OpsContent.MomentLost, MapRoadMoments.MessageFor(Id));
            Assert.IsTrue(MapRoadMoments.TryAnswer(Id, "change"));
            Assert.AreEqual("", MapRoadMoments.MessageFor(Id));
            Assert.AreEqual(2, _sent.Count);
            Assert.AreEqual(_sent[0]["idempotencyKey"], _sent[1]["idempotencyKey"]);
        }

        [Test]
        public void TheMomentPickedOnTheMap_ComesFirst_AndOnePutAwayWaitsOnTheTruck()
        {
            var early = Demo(0);
            Assert.IsTrue(MapRoadMoments.TryFind(MapDispatch.Road, MapDispatchDemo.UtcNow, out var moment));
            Assert.AreEqual(early, moment.DeliveryId);
            MapRoadMoments.Close(early);
            Assert.IsFalse(MapRoadMoments.TryFind(MapDispatch.Road, MapDispatchDemo.UtcNow, out _));
            MapDispatch.Road.TryGet(early, out var item);
            Assert.IsTrue(MapRoadMoments.IsOpen(item, MapDispatchDemo.UtcNow), "its bubble stays");
            MapRoadMoments.Reopen(early);
            Assert.IsTrue(MapRoadMoments.TryFind(MapDispatch.Road, MapDispatchDemo.UtcNow, out _));
        }

        // --- what the other drivers chose (contract §5a) ------------------------------------------------------------

        static Dictionary<string, object> Share(string id, object pct) => Map("choiceId", id, "pct", pct);

        [Test]
        public void TheOtherDriversShare_IsReadAsSent_AndAnythingElseIsNotShown()
        {
            ClientRoadMomentCrowd Read(params object[] rows)
            {
                var receipt = Receipt("change", 30000, "17000", 2);
                receipt["crowd"] = rows;
                Assert.IsTrue(ClientRoadMomentParser.TryReceipt(receipt, Id, out var answer), "the answer stands whatever the shares are");
                return answer.Crowd;
            }

            Assert.IsTrue(ClientRoadMomentParser.TryReceipt(Receipt("change", 30000, "17000", 2), Id, out var few));
            Assert.IsFalse(few.Crowd.Present, "few answers: the server sends none");
            var crowd = Read(Share("change", 68), Share("roadside", 32));
            Assert.AreEqual(68, crowd.SamePct);
            Assert.AreEqual(32, crowd.OtherPct);
            Assert.AreEqual(32, Read(Share("roadside", 68), Share("change", 32)).SamePct, "by name, not by place");
            Assert.AreEqual(0, Read(Share("change", 100), Share("roadside", 0)).OtherPct);
            Assert.IsFalse(Read(Share("change", 0), Share("roadside", 100)).Present, "the player is a driver too");
            Assert.IsFalse(Read(Share("change", 68), Share("roadside", 33)).Present);
            Assert.IsFalse(Read(Share("change", 50), Share("change", 50)).Present);
            Assert.IsFalse(Read(Share("change", "68"), Share("roadside", 32)).Present);
            Assert.IsFalse(Read(Share("change", 100)).Present);
            Assert.IsFalse(Read(Share("tow", 68), Share("help", 32)).Present, "another kind's answers");
        }

        [Test]
        public void TheSentence_FollowsTheShare()
        {
            string Key(int same) => MapRoadMomentCopy.Crowd(new ClientRoadMomentCrowd(same), key => key);
            Assert.AreEqual("", MapRoadMomentCopy.Crowd(default, key => key));
            Assert.AreEqual(OpsContent.MomentCrowdFew, Key(1));
            Assert.AreEqual(OpsContent.MomentCrowdFew, Key(44));
            Assert.AreEqual(OpsContent.MomentCrowdSplit, Key(45));
            Assert.AreEqual(OpsContent.MomentCrowdSplit, Key(55));
            Assert.AreEqual(OpsContent.MomentCrowdMost, Key(56));
            Assert.AreEqual(OpsContent.MomentCrowdMost, Key(100));
        }

        [Test]
        public void TheResult_ShowsTheShares_OnlyAfterAnAnswer_AndOnlyWhenTheServerSentThem([Values(1, 50, 83, 100)] int same)
        {
            Say("tr");
            Demo(0);
            var strip = Strip(Screens[0]);
            Assert.AreEqual("", strip.CrowdText, "never before the choice: it must not lead");
            MapRoadMoments.TryFind(MapDispatch.Road, MapDispatchDemo.UtcNow, out var moment);
            var plain = strip.CardRect.rect.height;
            strip.ShowForTests(moment, new ClientRoadMomentAnswer("change", 35000, 11000, 6));
            strip.Tick(0.1f);
            Assert.AreEqual("", strip.CrowdText);
            var without = strip.CardRect.rect.height;
            strip.ShowForTests(moment, new ClientRoadMomentAnswer("change", 35000, 11000, 6, false, false, new ClientRoadMomentCrowd(same)));
            strip.Tick(0.1f);
            StringAssert.Contains("%" + same, strip.CrowdText);
            StringAssert.Contains("%" + (100 - same), strip.CrowdText);
            Assert.Greater(strip.CardRect.rect.height, without);
            for (var i = 0; i < 10; i++)
                strip.Tick(0.1f);
            Assert.IsTrue(strip.ShowingResult);
            var mine = strip.CrowdSameBar.rect.width;
            if (same == 100)
                Assert.IsFalse(strip.CrowdOtherBar.gameObject.activeSelf);
            else
                Assert.AreEqual(same * 0.01f, mine / (mine + strip.CrowdOtherBar.rect.width), 0.045f, "the bar is as long as the number says");
            Assert.Greater(plain, 0f);
            Whole(strip, "shares " + same);
        }

        // --- the strip --------------------------------------------------------------------------------------------

        static readonly string[] DemoJobs = { MapDispatchDemo.JobKayseri, MapDispatchDemo.JobYalova, MapDispatchDemo.JobIzmir, MapDispatchDemo.JobAntalya };

        DateTime _demoNow;

        /// <summary>The demo's eight kinds: a job's first moment (0–3) or its second (4–7).</summary>
        string Demo(int job)
        {
            _demoNow = Now;
            MapDispatchDemo.MomentTurnForTests = job / DemoJobs.Length;
            job %= DemoJobs.Length;
            MapDispatchDemo.UseClockForTests(() => _demoNow);
            MapDispatchDemo.End();
            MapDispatchDemo.Begin();
            var id = DemoJobs[job];
            Assert.IsTrue(MapDispatch.TryAccept(id));
            Assert.IsTrue(MapDispatch.Jobs.TryGet(id, out var accepted));
            Assert.IsTrue(MapJobsEquipmentSelection.TrySelect(accepted, MapDispatch.Fleet, MapFleetKind.Truck, MapDispatchDemo.TruckA));
            Assert.IsTrue(MapJobsEquipmentSelection.TrySelect(accepted, MapDispatch.Fleet, MapFleetKind.Driver, MapDispatchDemo.DriverA));
            Assert.IsTrue(MapDispatch.TryStart(id));
            Assert.IsFalse(MapRoadMoments.TryFind(MapDispatch.Road, MapDispatchDemo.UtcNow, out _), "not at the gate");
            _demoNow = _demoNow.AddSeconds(75);
            MapDispatchDemo.Advance();
            return MapDispatch.Road.Items[0].DeliveryId;
        }

        MapRoadMomentStrip Strip(Vector2 screen)
        {
            Drop();
            _root = new GameObject("StripRoot", typeof(RectTransform), typeof(Canvas));
            ((RectTransform)_root.transform).sizeDelta = screen / MapHudLayout.CanvasScale(screen.x, screen.y);
            _strip = MapRoadMomentStrip.Attach(_root.transform);
            _strip.HookForTests(true);
            _strip.BlockedForTests = () => false;
            _strip.Place(screen.x, screen.y, Safe(screen));
            _strip.Tick(1f);
            return _strip;
        }

        void Drop()
        {
            if (_strip != null)
                _strip.HookForTests(false);
            if (_root != null)
                Object.DestroyImmediate(_root);
        }

        static Rect Safe(Vector2 screen) => screen.x == 852f ? new Rect(59f, 21f, 734f, 372f) : new Rect(Vector2.zero, screen);

        [Test]
        public void EveryWord_IsWhole_InEveryLanguage_OnEveryScreen([Values("en", "tr", "de")] string code, [Values(0, 1, 2, 3, 4, 5, 6, 7)] int job)
        {
            Say(code);
            foreach (var screen in Screens)
            {
                // Each answer, and each way a chance in it can go.
                for (var turn = 0; turn < 4; turn++)
                {
                    var choice = turn % 2;
                    var id = Demo(job);
                    var strip = Strip(screen);
                    var where = code + " " + strip.Moment.Moment.Type + " " + screen;
                    Assert.IsTrue(strip.Showing, where);
                    Whole(strip, where);
                    for (var i = 0; i < 2; i++)
                    {
                        var touch = UiButtons.TouchSize(strip.AnswerButton(i)) * MapHudLayout.CanvasScale(screen.x, screen.y) / UiScale.Screen(screen.y);
                        Assert.GreaterOrEqual(touch.x, 43.9f, where);
                        Assert.GreaterOrEqual(touch.y, 43.9f, where);
                        // Owner, 27 Dec: everything has a price, and the player sees it before choosing.
                        Assert.IsNotEmpty(strip.CaptionText(i), where + " gives");
                        Assert.IsNotEmpty(strip.CostText(i), where + " costs");
                    }

                    _demoNow = _demoNow.AddSeconds(turn < 2 ? 0 : 4);
                    strip.Answer(choice);
                    strip.Tick(0.1f);
                    MapDispatch.Road.TryGet(id, out var item);
                    var answer = item.Moment.Answer;
                    Assert.IsTrue(answer.Present, where + " answer " + choice);
                    if (answer.HasLuck)
                        Assert.AreEqual(turn < 2, answer.Lucky, where + " both ways are looked at");
                    Assert.IsTrue(answer.ExtraMs != 0 || answer.RewardMinor != 0 || answer.RewardXp != 0, where + " answer " + choice);
                    Assert.IsTrue(strip.ShowingResult, where + " answer " + choice);
                    Whole(strip, where + " answer " + choice + (answer.HasLuck && !answer.Lucky ? " unlucky" : ""));
                }
            }
        }

        [Test]
        public void AnAnswer_SaysWhatItGives_ThenWhatItCosts()
        {
            var culture = LocaleService.CurrentCulture;
            Func<string, string> line = key => MapDispatchCard.Resolve(key);
            string Gain(ClientRoadMomentChoice choice) => MapRoadMomentCopy.Gain(choice, "LGC", 2, culture, line).Replace('\u00a0', ' ');
            string Cost(ClientRoadMomentChoice choice) => MapRoadMomentCopy.Cost(choice, "LGC", 2, culture, line).Replace('\u00a0', ' ');
            var help = new ClientRoadMomentChoice("help", 30000, 29000, 3);
            StringAssert.Contains("+290", Gain(help));
            StringAssert.Contains("3 XP", Gain(help));
            StringAssert.Contains("geç", Cost(help));
            StringAssert.DoesNotContain("290", Cost(help));
            var fee = new ClientRoadMomentChoice("roadside", -35000, -11000, 0);
            StringAssert.Contains("erken", Gain(fee));
            StringAssert.Contains("\u2212110", Cost(fee));
            var chance = new ClientRoadMomentChoice("squeeze", 0, 41000, 0, 60, 0, -24000);
            StringAssert.Contains("%60", Gain(chance));
            StringAssert.Contains("+410", Gain(chance));
            StringAssert.StartsWith("yoksa", Cost(chance));
            StringAssert.Contains("\u2212240", Cost(chance));
        }

        [Test]
        public void TheDemo_ShowsAJobsTwoMomentsByTurns()
        {
            Demo(0);
            MapDispatchDemo.MomentTurnForTests = -1;
            MapDispatchDemo.End();
            MapDispatchDemo.Begin();
            var seen = new List<ClientRoadMomentType>();
            var trucks = new[] { MapDispatchDemo.TruckA, MapDispatchDemo.TruckB };
            var drivers = new[] { MapDispatchDemo.DriverA, MapDispatchDemo.DriverB };
            for (var i = 0; i < 2; i++)
            {
                Assert.IsTrue(MapDispatch.TryAccept(DemoJobs[i]));
                Assert.IsTrue(MapDispatch.Jobs.TryGet(DemoJobs[i], out var accepted));
                Assert.IsTrue(MapJobsEquipmentSelection.TrySelect(accepted, MapDispatch.Fleet, MapFleetKind.Truck, trucks[i]));
                Assert.IsTrue(MapJobsEquipmentSelection.TrySelect(accepted, MapDispatch.Fleet, MapFleetKind.Driver, drivers[i]));
                Assert.IsTrue(MapDispatch.TryStart(DemoJobs[i]));
                seen.Add(MapDispatch.Road.Items.First(item => item.ContractId == DemoJobs[i]).Moment.Type);
            }

            CollectionAssert.AreEqual(new[] { ClientRoadMomentType.FlatTire, ClientRoadMomentType.LooseLoad }, seen);
        }

        static void Whole(MapRoadMomentStrip strip, string where)
        {
            foreach (var text in strip.GetComponentsInChildren<Text>(false))
            {
                Assert.IsNotEmpty(text.text, where + " " + text.name);
                Assert.IsFalse(text.text.Contains("{") || text.text.Contains("…"), where + " " + text.name + " '" + text.text + "'");
                var box = text.rectTransform.rect;
                if (text.horizontalOverflow == HorizontalWrapMode.Wrap && text.name == "Story")
                    Assert.LessOrEqual(text.preferredHeight, box.height + 1.5f, where + " " + text.name + " '" + text.text + "'");
                else if (text.preferredHeight < text.fontSize * 1.9f)
                    Assert.LessOrEqual(text.preferredWidth, box.width + 1f, where + " " + text.name + " '" + text.text + "'");
            }
        }

        [Test]
        public void AnotherScreenSize_DrawsTheStripAsIfItWereNew()
        {
            Demo(0);
            var strip = Strip(Screens[0]);
            strip.Place(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            strip.Tick(1f);
            var moved = Sizes(strip);
            CollectionAssert.AreEqual(Sizes(Strip(Screens[1])), moved);
        }

        [Test]
        public void TurningThePhone_KeepsTheSizeOfEveryWord()
        {
            Demo(0);
            var scene = EditorSceneManager.OpenScene("Assets/Game/Scenes/WorldMapVerticalSlice.unity", OpenSceneMode.Additive);
            try
            {
                var shell = MapCommandShell.Attach(scene);
                shell.Apply(852f, 393f, new Rect(59f, 21f, 793f, 372f));
                var strip = shell.RoadMoment;
                strip.BlockedForTests = () => false;
                strip.Tick(1f);
                Assert.IsTrue(strip.Showing);
                var before = Sizes(strip);
                shell.Apply(852f, 393f, new Rect(0f, 21f, 793f, 372f));
                strip.Tick(1f);
                CollectionAssert.AreEqual(before, Sizes(strip));
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        static int[] Sizes(MapRoadMomentStrip strip) => strip.GetComponentsInChildren<Text>(false).Select(text => text.fontSize).ToArray();

        [Test]
        public void TheDemosAnswer_ChangesTheTripAsTheChoiceSaid()
        {
            var id = Demo(0);
            MapDispatch.Road.TryGet(id, out var before);
            var balance = long.Parse(MapDispatchDemo.BalanceMinor, CultureInfo.InvariantCulture);
            Assert.IsTrue(MapRoadMoments.TryAnswer(id, "change"));
            MapDispatch.Road.TryGet(id, out var after);
            Assert.AreEqual(35d, (DateTime.Parse(after.ExpectedArrivalAt, null, DateTimeStyles.RoundtripKind)
                - DateTime.Parse(before.ExpectedArrivalAt, null, DateTimeStyles.RoundtripKind)).TotalSeconds, 0.01d);
            Assert.AreEqual(11000, long.Parse(MapDispatchDemo.BalanceMinor, CultureInfo.InvariantCulture) - balance);
            Assert.IsTrue(after.Moment.Answer.Present);
        }

        [Test]
        public void EveryKind_HasItsOwnPicture_AndTheCalledVanComes()
        {
            var seen = new HashSet<Sprite>();
            var icons = new HashSet<string>();
            foreach (ClientRoadMomentType type in Enum.GetValues(typeof(ClientRoadMomentType)))
            {
                if (type == ClientRoadMomentType.Unknown)
                    continue;
                Assert.That(icons.Add(MapRoadMomentCopy.Icon(type)), Is.True, type + " shares an icon");
                Assert.That(UiIcons.Get(MapRoadMomentCopy.Icon(type)), Is.Not.Null, type.ToString());
                var picture = MapRoadMomentCopy.Picture(type);
                Assert.That(picture, Is.Not.Null, type.ToString());
                Assert.That(seen.Add(picture), Is.True, type + " shares a picture");
            }

            Assert.That(icons.Count, Is.EqualTo(8));
            Assert.That(seen.Count, Is.EqualTo(8));
            var van = MapRoadMomentCopy.Picture(ClientRoadMomentType.FlatTire, "roadside");
            Assert.That(van, Is.Not.Null);
            Assert.That(seen.Contains(van), Is.False);
            Assert.That(MapRoadMomentCopy.Picture(ClientRoadMomentType.StrandedCar, "tow"), Is.SameAs(van));
            Assert.That(MapRoadMomentCopy.Picture(ClientRoadMomentType.FlatTire, "change"), Is.SameAs(MapRoadMomentCopy.Picture(ClientRoadMomentType.FlatTire)));
            Assert.That(MapRoadMomentCopy.Picture(ClientRoadMomentType.Convoy, "overtake"), Is.SameAs(MapRoadMomentCopy.Picture(ClientRoadMomentType.Convoy)));
            foreach (var name in new[] { MapMomentSheet.Resource, MapMomentSheet.MoreResource })
            {
                var sheet = Resources.Load<Texture2D>(name);
                Assert.That(sheet, Is.Not.Null, name);
                Assert.That(new Vector2Int(sheet.width, sheet.height), Is.EqualTo(new Vector2Int(MapMomentSheet.Cell * MapMomentSheet.Columns, MapMomentSheet.Cell)), name);
            }
        }

        [Test]
        public void Keys_AreInEveryLanguage()
        {
            foreach (var line in OpsContent.Lines.Where(line => line.Key.StartsWith("ops.moment.", StringComparison.Ordinal) || line.Key.StartsWith("ops.traffic.", StringComparison.Ordinal)))
            {
                foreach (var text in new[] { line.English, line.Turkish, line.German })
                    Assert.IsNotEmpty(text, line.Key);
                Assert.AreEqual(Marks(line.English), Marks(line.Turkish), line.Key);
                Assert.AreEqual(Marks(line.English), Marks(line.German), line.Key);
            }
        }

        static string Marks(string text) => string.Concat("0123".Where(mark => text.Contains("{" + mark + "}")));
    }
}
