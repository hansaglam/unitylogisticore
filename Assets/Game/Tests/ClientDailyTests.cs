using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// DAILY_QUESTS_CONTRACT v1 on the client: getMyDailyState parsing (three quests in slot order, seven
    /// login days, money as minor-unit strings), the claim request allowlists (dayKey and slot only, no
    /// adRewardId), the session's gate and single in-flight read/claim that never retries, and the
    /// demo source answering LIVE_HOLD.
    /// </summary>
    public sealed class ClientDailyTests
    {
        ClientEnvironmentSettings _settings;

        [SetUp]
        public void SetUp()
        {
            FirebaseClient.ResetForTests();
            ClientConnectionAuthorization.ResetForTests();
            ClientEmulatorLiveAuthorization.ResetForTests();
            ClientJobsRuntime.ResetForTests();
            ClientDailyFunctionsInvoker.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            if (_settings != null)
                Object.DestroyImmediate(_settings);
            _settings = null;
            SetUp();
        }

        // ----- Parsing -----

        [Test]
        public void State_ParsesTheContractExample()
        {
            Assert.IsTrue(ClientDailyParser.TryParseState(State(), out var state));
            Assert.IsTrue(state.DailyReady);
            Assert.AreEqual("2026-12-11", state.DayKey);
            Assert.AreEqual("2026-12-11T21:00:00.000Z", state.NextResetAt);
            Assert.AreEqual("lc_dev_daily_quests_v1", state.RulesVersion);
            Assert.AreEqual(3, state.Level);
            Assert.AreEqual("LGC", state.Currency);
            Assert.AreEqual(2, state.Scale);
            Assert.AreEqual(3, state.Quests.Length);

            var easy = state.Quests[0];
            Assert.AreEqual(ClientDailySlots.Easy, easy.Slot);
            Assert.AreEqual("dq_easy_deliver_2", easy.QuestId);
            Assert.AreEqual(ClientDailyQuestTypes.Delivery, easy.Type);
            Assert.AreEqual(2, easy.Target);
            Assert.AreEqual(1, easy.Progress);
            Assert.IsFalse(easy.Claimable);
            Assert.AreEqual("50000", easy.RewardMinor);
            Assert.AreEqual(20, easy.RewardXp);

            var city = state.Quests[1];
            Assert.AreEqual(ClientDailyQuestTypes.City, city.Type);
            Assert.AreEqual("istanbul", city.CityId);
            Assert.IsTrue(city.Completed);
            Assert.IsTrue(city.Claimable);

            var hard = state.Quests[2];
            Assert.AreEqual(450, hard.MinDistanceKm);
            Assert.IsTrue(hard.Claimed);
            Assert.IsFalse(hard.Claimable, "claimed is never claimable");

            var login = state.Login;
            Assert.AreEqual(3, login.StreakDay);
            Assert.AreEqual(4, login.TodayDay);
            Assert.IsFalse(login.ClaimedToday);
            Assert.IsTrue(login.ClaimableToday);
            Assert.AreEqual("250000", login.TodayRewardMinor);
            Assert.AreEqual(7, login.Rewards.Length);
            Assert.AreEqual("1000000", login.Rewards[6].RewardMinor, "day 7: 10,000 LGC");
        }

        [Test]
        public void State_NotReadyCarriesNothingElse()
        {
            Assert.IsTrue(ClientDailyParser.TryParseState(
                new Dictionary<string, object> { { "hasCompany", true }, { "economyReady", true }, { "dailyReady", false } },
                out var state));
            Assert.IsFalse(state.DailyReady);
            Assert.IsTrue(state.HasCompany);
            Assert.AreEqual(0, state.Quests.Length);
            Assert.IsFalse(ClientDailyParser.TryParseState(new Dictionary<string, object> { { "hasCompany", true } }, out _), "dailyReady is required");
            Assert.IsFalse(ClientDailyParser.TryParseState(null, out _));
        }

        [Test]
        public void State_RejectsWhatTheClientWouldHaveToGuess()
        {
            AssertRejects(s => ((List<object>)s["quests"]).RemoveAt(2), "two quests");
            AssertRejects(s =>
            {
                var quests = (List<object>)s["quests"];
                var first = quests[0];
                quests[0] = quests[1];
                quests[1] = first;
            }, "slots out of order");
            AssertRejects(s => Quest(s, 0)["progress"] = 3L, "progress over target");
            AssertRejects(s => Quest(s, 0)["target"] = 0L, "no target");
            AssertRejects(s => Quest(s, 0)["rewardMinor"] = 500L, "money as a number");
            AssertRejects(s => Quest(s, 0)["rewardMinor"] = "5.00", "money not in minor units");
            AssertRejects(s => Quest(s, 0)["questId"] = "../x", "unsafe quest id");
            AssertRejects(s => ((List<object>)Login(s)["rewards"]).RemoveAt(6), "six login days");
            AssertRejects(s => ((Dictionary<string, object>)((List<object>)Login(s)["rewards"])[1])["day"] = 3L, "days out of order");
            AssertRejects(s => Login(s)["todayDay"] = 8L, "today past day 7");
            AssertRejects(s => s["dayKey"] = "11.12.2026", "day key shape");
            AssertRejects(s => s.Remove("login"), "no login block");
            AssertRejects(s => s.Remove("currency"), "no currency");

            var extra = State();
            extra["futureField"] = true;
            Quest(extra, 0)["hint"] = "x";
            Login(extra)["adDouble"] = new Dictionary<string, object> { { "status", "available" } };
            Assert.IsTrue(ClientDailyParser.TryParseState(extra, out _), "unknown fields are tolerated");
        }

        [Test]
        public void Login_MarksCollectedDaysFromTheBackendState()
        {
            var running = new ClientDailyLogin(3, false, true, 4, "250000", null);
            Assert.IsTrue(running.DayClaimed(1));
            Assert.IsTrue(running.DayClaimed(3));
            Assert.IsFalse(running.DayClaimed(4), "today not claimed yet");
            Assert.IsFalse(running.DayClaimed(7));

            var claimed = new ClientDailyLogin(4, true, false, 4, "250000", null);
            Assert.IsTrue(claimed.DayClaimed(4));
            Assert.IsFalse(claimed.DayClaimed(5));

            var broken = new ClientDailyLogin(0, false, true, 1, "100000", null);
            for (var day = 1; day <= 7; day++)
                Assert.IsFalse(broken.DayClaimed(day), "a broken streak starts again at day 1");
            Assert.IsFalse(running.DayClaimed(0));
        }

        // ----- Requests -----

        [Test]
        public void Requests_CarryOnlyTheDayKeyAndSlot()
        {
            var login = ClientValue.CommandRequest("key_1", ClientDailyRequests.LoginPayload("2026-12-11"));
            Assert.IsTrue(ClientDailyRequests.TryValidateCommandRequest(ClientDailyCallables.ClaimLoginReward, login));
            var quest = ClientValue.CommandRequest("key_2", ClientDailyRequests.QuestPayload("2026-12-11", ClientDailySlots.Hard));
            Assert.IsTrue(ClientDailyRequests.TryValidateCommandRequest(ClientDailyCallables.ClaimQuestReward, quest));

            var ad = ClientDailyRequests.LoginPayload("2026-12-11");
            ad["adRewardId"] = "ad_1";
            Assert.IsFalse(ClientDailyRequests.TryValidateCommandRequest(ClientDailyCallables.ClaimLoginReward, ClientValue.CommandRequest("k", ad)), "no ad double in v2.0");
            var amount = ClientDailyRequests.QuestPayload("2026-12-11", "easy");
            amount["rewardMinor"] = "50000";
            Assert.IsFalse(ClientDailyRequests.TryValidateCommandRequest(ClientDailyCallables.ClaimQuestReward, ClientValue.CommandRequest("k", amount)));
            Assert.IsFalse(ClientDailyRequests.TryValidateCommandRequest(ClientDailyCallables.ClaimQuestReward,
                ClientValue.CommandRequest("k", ClientDailyRequests.QuestPayload("2026-12-11", "legendary"))), "unknown slot");
            Assert.IsFalse(ClientDailyRequests.TryValidateCommandRequest(ClientDailyCallables.ClaimLoginReward,
                ClientValue.CommandRequest("k", ClientDailyRequests.LoginPayload(""))), "no day key");
            Assert.IsFalse(ClientDailyRequests.TryValidateCommandRequest(ClientDailyCallables.ClaimLoginReward,
                ClientValue.CommandRequest("bad key!", ClientDailyRequests.LoginPayload("2026-12-11"))), "unsafe idempotency key");
            Assert.IsFalse(ClientDailyRequests.TryValidateCommandRequest(ClientCallableCatalog.AcceptContract, login));
            Assert.IsFalse(ClientDailyRequests.TryValidateCommandRequest(ClientDailyCallables.GetMyDailyState, login));

            Assert.IsTrue(ClientDailyRequests.TryValidateReadRequest(ClientDailyRequests.ReadRequest()));
            Assert.IsFalse(ClientDailyRequests.TryValidateReadRequest(ClientValue.ReadRequest(10)));
            Assert.IsTrue(ClientDailyCallables.IsRead("getMyDailyState"));
            Assert.IsTrue(ClientDailyCallables.IsCommand("claimLoginReward"));
            Assert.IsTrue(ClientDailyCallables.IsCommand("claimQuestReward"));
            Assert.IsFalse(ClientDailyCallables.IsCommand("claimDailyQuest"), "the old draft name is gone");
        }

        // ----- Session -----

        [Test]
        public void Session_GatesThenReadsOnce()
        {
            var reads = 0;
            var session = new ClientDailySession();
            session.SetInvokers((name, payload, completed, failed) =>
            {
                reads++;
                Assert.AreEqual(ClientDailyCallables.GetMyDailyState, name);
                Assert.AreEqual(1, payload.Count);
                completed(Envelope(State()));
            }, null);

            ClientDailyReadOutcome outcome = default;
            session.ReadAsync(ReadyStatus(), true, o => outcome = o);
            Assert.AreEqual(ClientCallableFault.ConnectionHold, outcome.Fault);
            Assert.AreEqual(0, reads);

            ClientConnectionAuthorization.ApproveForTests();
            session.ReadAsync(ReadyStatus(), false, o => outcome = o);
            Assert.AreEqual(ClientCallableFault.MissingAuth, outcome.Fault);
            Assert.AreEqual(0, reads);

            session.ReadAsync(ReadyStatus(), true, o => outcome = o);
            Assert.IsTrue(outcome.Ok);
            Assert.AreEqual(1, reads);
            Assert.AreEqual("2026-12-11T10:00:00.000Z", outcome.ServerTime);
            Assert.AreEqual(39600d, DailyLiveSource.SecondsBetween(outcome.ServerTime, outcome.State.NextResetAt), 0.001d);
        }

        [Test]
        public void Session_MalformedAndDuplicateReads()
        {
            ClientConnectionAuthorization.ApproveForTests();
            Action<object> held = null;
            var session = new ClientDailySession();
            session.SetInvokers((name, payload, completed, failed) => held = completed, null);
            var outcomes = new List<ClientDailyReadOutcome>();
            session.ReadAsync(ReadyStatus(), true, outcomes.Add);
            session.ReadAsync(ReadyStatus(), true, outcomes.Add);
            Assert.AreEqual(ClientCallableFault.DuplicateInFlight, outcomes[0].Fault);
            Assert.AreEqual(1, session.ReadCount);
            var broken = State();
            broken.Remove("quests");
            held(Envelope(broken));
            Assert.AreEqual(ClientCallableFault.MalformedResponse, outcomes[1].Fault);
            Assert.IsFalse(session.Reading);
        }

        [Test]
        public void Session_ClaimIsOneIntentAndLiveHoldIsNeverRetried()
        {
            BindLocal();
            var calls = 0;
            IReadOnlyDictionary<string, object> sent = null;
            var session = new ClientDailySession();
            session.SetInvokers(null, (name, request, completed, failed) =>
            {
                calls++;
                sent = request;
                failed(new ClientCommandException("LIVE_HOLD"));
            });

            ClientCommandOutcome outcome = default;
            session.ClaimAsync(ClientDailyCallables.ClaimQuestReward, "2026-12-11", ClientDailySlots.Medium, ReadyStatus(), true, o => outcome = o);
            Assert.AreEqual(1, calls);
            Assert.AreEqual(ClientCallableFault.ConnectionHold, outcome.Fault);
            Assert.AreEqual("LIVE_HOLD", outcome.DetailsCode);
            Assert.AreEqual(OpsContent.ErrorLiveHold, DailyClaimResult.From(outcome).MessageKey);
            Assert.IsTrue(ClientDailyRequests.TryValidateCommandRequest(ClientDailyCallables.ClaimQuestReward, sent));
            Assert.AreEqual(1, session.CommandCount, "never retried");

            session.ClaimAsync(ClientDailyCallables.ClaimQuestReward, "not-a-day", ClientDailySlots.Medium, ReadyStatus(), true, o => outcome = o);
            Assert.AreEqual("INVALID_ARGUMENT", outcome.DetailsCode);
            Assert.AreEqual(1, calls, "an invalid claim never goes out");
            session.ClaimAsync(ClientDailyCallables.GetMyDailyState, "2026-12-11", "", ReadyStatus(), true, o => outcome = o);
            Assert.AreEqual(1, calls, "a read name is not a command");
        }

        [Test]
        public void FunctionsInvoker_HoldsClaimsWhileLiveCommandsAreOff()
        {
            BindLocal();
            Exception error = null;
            var request = ClientValue.CommandRequest("key_1", ClientDailyRequests.LoginPayload("2026-12-11"));
            ClientDailyFunctionsInvoker.Command(ClientDailyCallables.ClaimLoginReward, request, _ => Assert.Fail("no call"), e => error = e);
            Assert.IsInstanceOf<ClientCommandException>(error);
            Assert.AreEqual("LIVE_HOLD", ((ClientCommandException)error).DetailsCode);
            Assert.AreEqual(1, ClientDailyFunctionsInvoker.CommandDispatchAttempts);
            Assert.AreEqual(0, ClientDailyFunctionsInvoker.CommandCallAsyncAttempts, "CallAsync is never reached");
        }

        // ----- Sources and results -----

        [Test]
        public void ClaimResults_MapToTheScreensCopy()
        {
            Assert.AreEqual(OpsContent.DailyDone, DailyClaimResult.From(new ClientCommandOutcome(ClientCallableFault.None, default, "", 1)).MessageKey);
            Assert.AreEqual(OpsContent.ErrorLiveHold, DailyClaimResult.From(new ClientCommandOutcome(ClientCallableFault.ConnectionHold, default, "", 0)).MessageKey);
            Assert.AreEqual(OpsContent.DailyUncertain, DailyClaimResult.From(new ClientCommandOutcome(ClientCallableFault.Timeout, default, "", 0)).MessageKey);
            Assert.AreEqual(OpsContent.DailyUncertain, DailyClaimResult.From(new ClientCommandOutcome(ClientCallableFault.MalformedResponse, default, "", 0)).MessageKey);
            Assert.AreEqual(OpsContent.ErrorQuestExpired, DailyClaimResult.From(new ClientCommandOutcome(ClientCallableFault.NonRetryableCommand, default, "QUEST_EXPIRED", 0)).MessageKey);
            Assert.AreEqual(OpsContent.ErrorLoginRewardClaimed, DailyClaimResult.Failure("LOGIN_REWARD_CLAIMED").MessageKey);
            Assert.AreEqual(-1d, DailyLiveSource.SecondsBetween("", "2026-12-11T21:00:00.000Z"));
        }

        [Test]
        public void DemoSource_AnswersLiveHoldAndCountsDown()
        {
            var demo = new DailyDemoSource(10f);
            Assert.IsTrue(demo.IsDemo);
            Assert.IsTrue(demo.TryGetState(out var state));
            Assert.IsTrue(state.DailyReady);
            Assert.AreEqual(3, state.Quests.Length);
            Assert.AreEqual(4, state.Login.TodayDay);
            Assert.AreEqual(DailyDemoSource.DemoResetSeconds, demo.ResetSeconds(10f), 0.001d);
            Assert.AreEqual(DailyDemoSource.DemoResetSeconds - 60d, demo.ResetSeconds(70f), 0.001d);

            DailyClaimResult result = default;
            demo.ClaimLogin(r => result = r);
            Assert.IsFalse(result.Ok);
            Assert.AreEqual("LIVE_HOLD", result.ErrorCode);
            Assert.AreEqual(OpsContent.ErrorLiveHold, result.MessageKey);
            demo.ClaimQuest(ClientDailySlots.Medium, r => result = r);
            Assert.AreEqual(OpsContent.ErrorLiveHold, result.MessageKey);
            Assert.AreEqual(2, demo.Claims);
        }

        // ----- Fixtures -----

        static void AssertRejects(Action<Dictionary<string, object>> breakIt, string label)
        {
            var state = State();
            breakIt(state);
            Assert.IsFalse(ClientDailyParser.TryParseState(state, out _), label);
        }

        static Dictionary<string, object> Quest(Dictionary<string, object> state, int index)
        {
            return (Dictionary<string, object>)((List<object>)state["quests"])[index];
        }

        static Dictionary<string, object> Login(Dictionary<string, object> state)
        {
            return (Dictionary<string, object>)state["login"];
        }

        internal static Dictionary<string, object> State()
        {
            var rewards = new List<object>();
            string[] minors = { "100000", "150000", "200000", "250000", "300000", "400000", "1000000" };
            for (var i = 0; i < minors.Length; i++)
            {
                rewards.Add(new Dictionary<string, object>
                {
                    { "day", (long)(i + 1) }, { "rewardMinor", minors[i] }, { "rewardXp", 0L }, { "altin", 0L }
                });
            }

            return new Dictionary<string, object>
            {
                { "hasCompany", true },
                { "economyReady", true },
                { "dailyReady", true },
                { "dayKey", "2026-12-11" },
                { "dayStartsAt", "2026-12-10T21:00:00.000Z" },
                { "nextResetAt", "2026-12-11T21:00:00.000Z" },
                { "rulesVersion", "lc_dev_daily_quests_v1" },
                { "level", 3L },
                {
                    "quests",
                    new List<object>
                    {
                        QuestRow("easy", "dq_easy_deliver_2", "delivery", 2, 1, false, false, "50000", 20,
                            new Dictionary<string, object> { { "minDistanceKm", 0L } }),
                        QuestRow("medium", "dq_medium_city_istanbul", "city", 1, 1, true, false, "150000", 40,
                            new Dictionary<string, object> { { "cityId", "istanbul" } }),
                        QuestRow("hard", "dq_hard_long_2", "delivery", 2, 2, true, true, "300000", 80,
                            new Dictionary<string, object> { { "minDistanceKm", 450L } })
                    }
                },
                {
                    "login",
                    new Dictionary<string, object>
                    {
                        { "streakDay", 3L },
                        { "claimedToday", false },
                        { "claimableToday", true },
                        { "todayDay", 4L },
                        { "todayRewardMinor", "250000" },
                        { "rewards", rewards },
                        { "adDouble", new Dictionary<string, object> { { "status", "deferred" } } }
                    }
                },
                { "currency", "LGC" },
                { "scale", 2L }
            };
        }

        static Dictionary<string, object> QuestRow(
            string slot, string questId, string type, long target, long progress, bool completed, bool claimed,
            string reward, long xp, Dictionary<string, object> parameters)
        {
            return new Dictionary<string, object>
            {
                { "slot", slot },
                { "questId", questId },
                { "type", type },
                { "difficulty", slot },
                { "target", target },
                { "progress", progress },
                { "completed", completed },
                { "claimable", completed && !claimed },
                { "claimed", claimed },
                { "rewardMinor", reward },
                { "rewardXp", xp },
                { "params", parameters }
            };
        }

        static Dictionary<string, object> Envelope(object result)
        {
            return new Dictionary<string, object>
            {
                { "protocolVersion", 1L },
                { "serverTime", "2026-12-11T10:00:00.000Z" },
                { "result", result }
            };
        }

        void BindLocal()
        {
            _settings = ScriptableObject.CreateInstance<ClientEnvironmentSettings>();
            _settings.Configure(
                ClientBackendEnvironment.LocalEmulator,
                ClientProtocol.DemoProjectId,
                "local-app",
                "fake-api-key",
                "127.0.0.1",
                ClientLocalEmulatorSecurity.FirestorePort,
                ClientLocalEmulatorSecurity.AuthPort,
                ClientLocalEmulatorSecurity.FunctionsOrigin,
                ClientProtocol.FunctionsRegion);
            ClientJobsRuntime.BindForTests(ReadyStatus(), new ClientReadSession(), _settings);
        }

        static ClientBackendStatus ReadyStatus()
        {
            return new ClientBackendStatus(
                ClientBackendEnvironment.LocalEmulator,
                ClientConnectionDecision.ConnectToEmulator,
                ClientBackendPhase.Ready,
                "");
        }
    }
}
