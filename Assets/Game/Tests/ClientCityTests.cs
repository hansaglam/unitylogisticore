using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Map;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// CITY_UNLOCK_CONTRACT §6–§7 on the client (Ş8): getMyCityState parsing (tolerant of unknown fields, strict on
    /// what the client would have to guess), the command allowlists (the city id only), the session's gate and single
    /// in-flight read/command that never retries, the store (trusted, fixture, Ankara fallback) and the command gating
    /// (trusted state only, LIVE_HOLD, one tap one call, the read asked again after the backend took a command).
    /// </summary>
    public sealed class ClientCityTests
    {
        const string Uid = "player-city-test";
        ClientEnvironmentSettings _settings;

        [SetUp]
        public void SetUp()
        {
            FirebaseClient.ResetForTests();
            ClientConnectionAuthorization.ResetForTests();
            ClientEmulatorLiveAuthorization.ResetForTests();
            ClientJobsRuntime.ResetForTests();
            ClientCityFunctionsInvoker.ResetForTests();
            MapCityStateRead.ResetForTests();
            MapCityStore.ClearOverride();
            MapCityCommands.ResetForTests();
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
        public void State_ParsesTheContractShape()
        {
            Assert.IsTrue(ClientCityParser.TryParseState(State(), out var state));
            Assert.AreEqual("tr-06-ankara", state.HeadquartersCityId);
            Assert.IsTrue(state.HasHeadquarters);
            Assert.AreEqual("city_unlock_v1", state.RulesVersion);
            Assert.AreEqual("LGC", state.Currency);
            Assert.AreEqual(2, state.Scale);
            Assert.AreEqual(4, state.Count);

            Assert.IsTrue(state.TryGet("tr-06-ankara", out var ankara));
            Assert.IsTrue(ankara.Open);
            Assert.IsTrue(ankara.IsStartCity, "a start city has no ring");
            Assert.IsFalse(ankara.HasPrice);
            Assert.AreEqual(0, ankara.RequiredLevel);
            Assert.IsFalse(ankara.HasFirstDeliveryBonus);

            Assert.IsTrue(state.TryGet("tr-71-kirikkale", out var free));
            Assert.IsTrue(free.Open);
            Assert.IsTrue(free.FreeNeighbour);
            Assert.AreEqual(1, free.Ring);
            Assert.AreEqual("620000", free.PriceMinor);
            Assert.AreEqual(2, free.RequiredLevel);
            Assert.AreEqual("155000", free.FirstDeliveryBonusMinor);
            Assert.IsFalse(free.FirstDeliveryBonusPaid);

            Assert.IsTrue(state.TryGet("tr-04-agri", out var agri));
            Assert.IsFalse(agri.Open);
            Assert.AreEqual(4, agri.Ring);
            Assert.AreEqual("2480000", agri.PriceMinor);
            Assert.AreEqual(8, agri.RequiredLevel);
            Assert.IsFalse(state.IsOpen("tr-04-agri"));
            Assert.IsFalse(state.TryGet("tr-99-nowhere", out _));
        }

        /// <summary>
        /// The backend's implemented getMyCityState and selectHeadquarters (cities.ts, merged with Ş9): extra fields
        /// (hasCompany, start, headquarters, openCityCount), a headquarters row that carries the catalog bonus with
        /// firstDeliveryBonusPaid null (never paid there: no bonus), no openedCityIds, and the not-ready answer.
        /// </summary>
        [Test]
        public void State_ParsesTheBackendsImplementedShape()
        {
            var raw = new Dictionary<string, object>
            {
                { "hasCompany", true }, { "economyReady", true }, { "rulesVersion", "city_unlock_v1" },
                { "headquartersCityId", "tr-50-nevsehir" }, { "currency", "LGC" }, { "scale", 2L }, { "openCityCount", 11L },
                {
                    "cities", new List<object>
                    {
                        Backend("tr-01-adana", true, true, false, false, null, null, null, null, null),
                        Backend("tr-50-nevsehir", true, false, true, false, 1L, "620000", 2L, "155000", null),
                        Backend("tr-68-aksaray", true, false, false, true, 1L, "620000", 2L, "155000", false),
                        Backend("tr-02-adiyaman", false, false, false, false, 2L, "1240000", 4L, "310000", false)
                    }
                }
            };
            Assert.IsTrue(ClientCityParser.TryParseState(raw, out var state));
            Assert.AreEqual("tr-50-nevsehir", state.HeadquartersCityId);
            Assert.IsTrue(state.TryGet("tr-50-nevsehir", out var hq));
            Assert.IsFalse(hq.HasFirstDeliveryBonus, "the headquarters gets no first-delivery bonus (decision 2)");
            Assert.IsTrue(state.TryGet("tr-68-aksaray", out var free));
            Assert.AreEqual("155000", free.FirstDeliveryBonusMinor);
            Assert.IsFalse(free.FirstDeliveryBonusPaid);
            Row(raw, 2)["firstDeliveryBonusPaid"] = "no";
            Assert.IsFalse(ClientCityParser.TryParseState(raw, out _), "paid must be a bool or null");

            var notReady = new Dictionary<string, object> { { "hasCompany", true }, { "economyReady", false } };
            Assert.IsTrue(ClientCityParser.IsNotReady(notReady));
            Assert.IsFalse(ClientCityParser.TryParseState(notReady, out _));
            Assert.IsFalse(ClientCityParser.IsNotReady(raw));

            var hqResult = new Dictionary<string, object>
            {
                { "headquartersCityId", "tr-50-nevsehir" },
                { "freeNeighbourCityIds", new List<object> { "tr-68-aksaray", "tr-38-kayseri" } },
                { "openCityCount", 11L }
            };
            Assert.IsTrue(ClientCityParser.TryParseHeadquarters(hqResult, out var parsed));
            CollectionAssert.AreEqual(new[] { "tr-68-aksaray", "tr-38-kayseri" }, parsed.FreeNeighbourCityIds);
            Assert.AreEqual(0, parsed.OpenedCityIds.Length);
        }

        static Dictionary<string, object> Backend(string id, bool open, bool start, bool headquarters, bool free,
            object ring, object price, object level, object bonus, object paid)
        {
            return new Dictionary<string, object>
            {
                { "cityId", id }, { "open", open }, { "start", start }, { "headquarters", headquarters },
                { "freeNeighbour", free }, { "ring", ring }, { "price", price }, { "requiredLevel", level },
                { "firstDeliveryBonus", bonus }, { "firstDeliveryBonusPaid", paid }
            };
        }

        [Test]
        public void State_ToleratesUnknownFieldsAndNoHeadquartersYet()
        {
            var raw = State();
            raw["headquartersCityId"] = null;
            raw["season"] = "winter";
            Row(raw, 2)["tooltip"] = new Dictionary<string, object> { { "x", 1L } };
            Row(raw, 0).Remove("freeNeighbour");
            Row(raw, 0).Remove("firstDeliveryBonusPaid");
            Assert.IsTrue(ClientCityParser.TryParseState(raw, out var state));
            Assert.IsFalse(state.HasHeadquarters);
            Assert.AreEqual("", state.HeadquartersCityId);

            raw.Remove("headquartersCityId");
            raw.Remove("rulesVersion");
            Assert.IsTrue(ClientCityParser.TryParseState(raw, out state), "an absent headquarters is none yet");
            Assert.IsFalse(state.HasHeadquarters);
        }

        /// <summary>
        /// Akış 7 (CITY_UNLOCK_CONTRACT §7, 5381ef0): while no headquarters is chosen the read carries each city's two
        /// free neighbours; the client shows them and never computes them. After a choice the field is ignored.
        /// </summary>
        [Test]
        public void State_ReadsTheHeadquartersPreview_AndRejectsABrokenOne()
        {
            var raw = WithOptions();
            Assert.IsTrue(ClientCityParser.TryParseState(raw, out var state));
            Assert.IsTrue(state.HasHeadquartersOptions);
            Assert.IsTrue(state.TryFreeNeighbours("tr-06-ankara", out var first, out var second));
            Assert.AreEqual("tr-71-kirikkale", first, "the backend's order");
            Assert.AreEqual("tr-18-cankiri", second);
            Assert.IsTrue(state.TryFreeNeighbours("tr-04-agri", out first, out second));
            Assert.AreEqual("tr-71-kirikkale", first);
            Assert.IsFalse(state.TryFreeNeighbours("tr-34-istanbul", out _, out _), "not in the read: never guessed");
            Assert.IsFalse(state.TryFreeNeighbours(null, out _, out _));

            raw = WithOptions();
            raw.Remove("headquartersOptions");
            Assert.IsTrue(ClientCityParser.TryParseState(raw, out state), "an older backend without the preview");
            Assert.IsFalse(state.HasHeadquartersOptions);
            Assert.IsFalse(state.TryFreeNeighbours("tr-06-ankara", out _, out _));

            raw = WithOptions();
            raw["headquartersCityId"] = "tr-06-ankara";
            Assert.IsTrue(ClientCityParser.TryParseState(raw, out state), "with a headquarters the field is not read");
            Assert.IsFalse(state.HasHeadquartersOptions);
            raw["headquartersOptions"] = "junk";
            Assert.IsTrue(ClientCityParser.TryParseState(raw, out _), "not read, so not judged");

            RejectsOptions(o => o["headquartersOptions"] = "tr-06-ankara", "not a list");
            RejectsOptions(o => Options(o).RemoveAt(3), "a city missing");
            RejectsOptions(o => Options(o).Add(Option("tr-06-ankara", "tr-71-kirikkale", "tr-18-cankiri")), "a city twice");
            RejectsOptions(o => Options(o)[0] = Option("tr-34-istanbul", "tr-71-kirikkale", "tr-18-cankiri"), "a city not in the read");
            RejectsOptions(o => Options(o)[0] = Option("tr-06-ankara", "tr-71-kirikkale"), "one neighbour");
            RejectsOptions(o => Options(o)[0] = Option("tr-06-ankara", "tr-71-kirikkale", "tr-18-cankiri", "tr-04-agri"), "three");
            RejectsOptions(o => Options(o)[0] = Option("tr-06-ankara", "tr-71-kirikkale", "tr-71-kirikkale"), "the same twice");
            RejectsOptions(o => Options(o)[1] = Option("tr-71-kirikkale", "tr-71-kirikkale", "tr-04-agri"), "itself");
            RejectsOptions(o => Options(o)[1] = Option("tr-71-kirikkale", "tr-06-ankara", "tr-04-agri"), "a start city");
            RejectsOptions(o => Options(o)[1] = Option("tr-71-kirikkale", "tr-35-izmir", "tr-04-agri"), "a city not in the read");
            RejectsOptions(o => Options(o)[1] = Option("tr-71-kirikkale", "tr 18", "tr-04-agri"), "an unsafe id");
            RejectsOptions(o => ((Dictionary<string, object>)Options(o)[2]).Remove("cityId"), "no city id");
        }

        static Dictionary<string, object> WithOptions()
        {
            var raw = State();
            raw["headquartersCityId"] = null;
            raw["headquartersOptions"] = new List<object>
            {
                Option("tr-06-ankara", "tr-71-kirikkale", "tr-18-cankiri"),
                Option("tr-71-kirikkale", "tr-18-cankiri", "tr-04-agri"),
                Option("tr-18-cankiri", "tr-71-kirikkale", "tr-04-agri"),
                Option("tr-04-agri", "tr-71-kirikkale", "tr-18-cankiri")
            };
            return raw;
        }

        static List<object> Options(Dictionary<string, object> raw)
        {
            return (List<object>)raw["headquartersOptions"];
        }

        static Dictionary<string, object> Option(string cityId, params string[] neighbours)
        {
            return new Dictionary<string, object>
            {
                { "cityId", cityId },
                { "freeNeighbourCityIds", new List<object>(neighbours) }
            };
        }

        static void RejectsOptions(System.Action<Dictionary<string, object>> change, string label)
        {
            var raw = WithOptions();
            change(raw);
            Assert.IsFalse(ClientCityParser.TryParseState(raw, out _), label);
        }

        [Test]
        public void State_RejectsWhatTheClientWouldHaveToGuess()
        {
            AssertRejects(s => s.Remove("cities"), "no city list");
            AssertRejects(s => s.Remove("currency"), "no currency");
            AssertRejects(s => s["scale"] = "2", "scale as text");
            AssertRejects(s => Row(s, 3)["price"] = "24.800", "price not in minor units");
            AssertRejects(s => Row(s, 3)["price"] = 2480000L, "price as a number");
            AssertRejects(s => Row(s, 3)["requiredLevel"] = null, "a ring without its level");
            AssertRejects(s => Row(s, 3)["ring"] = null, "a price without its ring");
            AssertRejects(s => Row(s, 0)["ring"] = 1L, "a ring on a start city without price");
            AssertRejects(s => Row(s, 3)["ring"] = 0L, "ring 0");
            AssertRejects(s => Row(s, 3).Remove("open"), "open missing");
            AssertRejects(s => Row(s, 3)["open"] = "false", "open as text");
            AssertRejects(s => Row(s, 3)["cityId"] = "tr 04 ağrı", "an unsafe city id");
            AssertRejects(s => Row(s, 1)["firstDeliveryBonus"] = "-5", "negative bonus");
            AssertRejects(s => ((List<object>)s["cities"]).Add(Row(s, 2)), "a repeated city");
            AssertRejects(s => s["headquartersCityId"] = "tr-04-agri", "a headquarters that is not open");
            AssertRejects(s => s["headquartersCityId"] = "tr-35-izmir", "a headquarters that is not listed");
            AssertRejects(s => s["headquartersCityId"] = 6L, "a headquarters that is not an id");
            Assert.IsFalse(ClientCityParser.TryParseState("cities", out _));
            Assert.IsFalse(ClientCityParser.TryParseState(null, out _));
        }

        [Test]
        public void CommandResults_ParseAndRejectGuesses()
        {
            Assert.IsTrue(ClientCityParser.TryParseHeadquarters(HeadquartersResult(), out var hq));
            Assert.AreEqual("tr-06-ankara", hq.HeadquartersCityId);
            CollectionAssert.AreEqual(new[] { "tr-06-ankara", "tr-71-kirikkale", "tr-18-cankiri" }, hq.OpenedCityIds);
            CollectionAssert.AreEqual(new[] { "tr-71-kirikkale", "tr-18-cankiri" }, hq.FreeNeighbourCityIds);
            var noList = HeadquartersResult();
            noList.Remove("freeNeighbourCityIds");
            Assert.IsFalse(ClientCityParser.TryParseHeadquarters(noList, out _));

            Assert.IsTrue(ClientCityParser.TryParseUnlock(UnlockResult(), out var unlock));
            Assert.AreEqual("tr-04-agri", unlock.CityId);
            Assert.AreEqual("2480000", unlock.PriceMinor);
            Assert.AreEqual("520000", unlock.BalanceMinor);
            Assert.AreEqual("LGC", unlock.Currency);
            Assert.AreEqual(2, unlock.Scale);
            var badBalance = UnlockResult();
            badBalance["balance"] = "5200.00";
            Assert.IsFalse(ClientCityParser.TryParseUnlock(badBalance, out _));
        }

        [Test]
        public void Requests_CarryOnlyTheCityId()
        {
            Assert.IsTrue(ClientCityRequests.TryValidateReadRequest(ClientCityRequests.ReadRequest()));
            Assert.IsFalse(ClientCityRequests.TryValidateReadRequest(ClientValue.ReadRequest(10)));

            var request = ClientValue.CommandRequest("key_1", ClientCityRequests.CityPayload("tr-04-agri"));
            Assert.IsTrue(ClientCityRequests.TryValidateCommandRequest(ClientCityCallables.UnlockCity, request));
            Assert.IsTrue(ClientCityRequests.TryValidateCommandRequest(ClientCityCallables.SelectHeadquarters, request));
            Assert.IsFalse(ClientCityRequests.TryValidateCommandRequest(ClientCityCallables.GetMyCityState, request), "a read is not a command");

            var priced = ClientCityRequests.CityPayload("tr-04-agri");
            priced["price"] = "2480000";
            Assert.IsFalse(ClientCityRequests.TryValidateCommandRequest(ClientCityCallables.UnlockCity, ClientValue.CommandRequest("key_1", priced)), "never a price");
            var uid = ClientCityRequests.CityPayload("tr-04-agri");
            uid["uid"] = Uid;
            Assert.IsFalse(ClientCityRequests.TryValidateCommandRequest(ClientCityCallables.UnlockCity, ClientValue.CommandRequest("key_1", uid)), "never a UID");
            Assert.IsFalse(ClientCityRequests.TryValidateCommandRequest(ClientCityCallables.UnlockCity, ClientValue.CommandRequest("key_1", ClientCityRequests.CityPayload(""))));
            Assert.IsFalse(ClientCityRequests.TryValidateCommandRequest(ClientCityCallables.UnlockCity, ClientValue.CommandRequest("", ClientCityRequests.CityPayload("tr-04-agri"))), "no idempotency key");

            Assert.IsTrue(ClientCityCallables.IsRead("getMyCityState"));
            Assert.IsTrue(ClientCityCallables.IsCommand("selectHeadquarters"));
            Assert.IsTrue(ClientCityCallables.IsCommand("unlockCity"));
        }

        // ----- Session -----

        [Test]
        public void Session_GatesThenReadsOnce()
        {
            var reads = 0;
            var session = new ClientCitySession();
            session.SetInvokers((name, payload, completed, failed) =>
            {
                reads++;
                Assert.AreEqual(ClientCityCallables.GetMyCityState, name);
                Assert.AreEqual(1, payload.Count);
                completed(Envelope(State()));
            }, null);

            ClientCityReadOutcome outcome = default;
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
            Assert.AreEqual("tr-06-ankara", outcome.State.HeadquartersCityId);
        }

        [Test]
        public void Session_MalformedAndDuplicateReads()
        {
            ClientConnectionAuthorization.ApproveForTests();
            Action<object> held = null;
            var session = new ClientCitySession();
            session.SetInvokers((name, payload, completed, failed) => held = completed, null);
            var outcomes = new List<ClientCityReadOutcome>();
            session.ReadAsync(ReadyStatus(), true, outcomes.Add);
            session.ReadAsync(ReadyStatus(), true, outcomes.Add);
            Assert.AreEqual(ClientCallableFault.DuplicateInFlight, outcomes[0].Fault);
            Assert.AreEqual(1, session.ReadCount);
            var broken = State();
            broken.Remove("cities");
            held(Envelope(broken));
            Assert.AreEqual(ClientCallableFault.MalformedResponse, outcomes[1].Fault);
            Assert.IsFalse(session.Reading);
        }

        [Test]
        public void Session_CommandIsOneIntentAndLiveHoldIsNeverRetried()
        {
            BindLocal();
            var calls = 0;
            IReadOnlyDictionary<string, object> sent = null;
            var session = new ClientCitySession();
            session.SetInvokers(null, (name, request, completed, failed) =>
            {
                calls++;
                sent = request;
                failed(new ClientCommandException("LIVE_HOLD"));
            });

            ClientCommandOutcome outcome = default;
            session.CommandAsync(ClientCityCallables.UnlockCity, "tr-04-agri", ReadyStatus(), true, o => outcome = o);
            Assert.AreEqual(1, calls);
            Assert.AreEqual(ClientCallableFault.ConnectionHold, outcome.Fault);
            Assert.AreEqual("LIVE_HOLD", outcome.DetailsCode);
            Assert.IsTrue(ClientCityRequests.TryValidateCommandRequest(ClientCityCallables.UnlockCity, sent));
            Assert.AreEqual(1, session.CommandCount, "never retried");

            var firstKey = (string)sent["idempotencyKey"];
            session.CommandAsync(ClientCityCallables.UnlockCity, "tr-04-agri", ReadyStatus(), true, o => outcome = o);
            Assert.AreEqual(2, calls, "a second tap is a second intent");
            Assert.AreNotEqual(firstKey, (string)sent["idempotencyKey"], "with its own idempotency key");

            session.CommandAsync(ClientCityCallables.UnlockCity, "not a city", ReadyStatus(), true, o => outcome = o);
            Assert.AreEqual("INVALID_ARGUMENT", outcome.DetailsCode);
            Assert.AreEqual(2, calls, "an invalid command never goes out");
            session.CommandAsync(ClientCityCallables.GetMyCityState, "tr-04-agri", ReadyStatus(), true, o => outcome = o);
            Assert.AreEqual(2, calls, "a read name is not a command");

            session.SetInvokers(null, (name, request, completed, failed) =>
            {
                calls++;
                failed(new ClientCommandException("LEVEL_TOO_LOW"));
            });
            session.CommandAsync(ClientCityCallables.UnlockCity, "tr-04-agri", ReadyStatus(), true, o => outcome = o);
            Assert.AreEqual(3, calls);
            Assert.AreEqual("LEVEL_TOO_LOW", outcome.DetailsCode);
            Assert.AreEqual(ClientCallableFault.NonRetryableCommand, outcome.Fault);
        }

        [Test]
        public void FunctionsInvoker_HoldsCommandsWhileLiveCommandsAreOff()
        {
            BindLocal();
            foreach (var callable in new[] { ClientCityCallables.SelectHeadquarters, ClientCityCallables.UnlockCity })
            {
                Exception error = null;
                var request = ClientValue.CommandRequest("key_1", ClientCityRequests.CityPayload("tr-06-ankara"));
                ClientCityFunctionsInvoker.Command(callable, request, _ => Assert.Fail("no call"), e => error = e);
                Assert.IsInstanceOf<ClientCommandException>(error, callable);
                Assert.AreEqual("LIVE_HOLD", ((ClientCommandException)error).DetailsCode, callable);
            }

            Assert.AreEqual(2, ClientCityFunctionsInvoker.CommandDispatchAttempts);
            Assert.AreEqual(0, ClientCityFunctionsInvoker.CommandCallAsyncAttempts, "CallAsync is never reached");
        }

        // ----- Store -----

        [Test]
        public void Store_FallsBackToAnkaraUntilTheReadNamesAHeadquarters()
        {
            Assert.AreEqual(MapCityStateStatus.Unconfigured, MapCityStore.Current.Status);
            Assert.IsFalse(MapCityStore.Current.HasHeadquarters);
            Assert.AreEqual("tr-06-ankara", MapCityStore.HeadquartersOrFallback);
            Assert.IsFalse(MapCityStore.Current.IsOpen("tr-06-ankara"), "unknown is not open");

            var raw = State();
            raw["headquartersCityId"] = null;
            Assert.IsTrue(ClientCityParser.TryParseState(raw, out var none));
            Assert.IsTrue(MapCityStore.TryApplyTrusted(none));
            Assert.IsTrue(MapCityStore.Current.Ready);
            Assert.AreEqual("tr-06-ankara", MapCityStore.HeadquartersOrFallback, "a player who has not chosen yet");

            var chosen = State();
            Row(chosen, 3)["open"] = true;
            chosen["headquartersCityId"] = "tr-04-agri";
            Assert.IsTrue(ClientCityParser.TryParseState(chosen, out var agri));
            var version = MapCityStore.Version;
            var changed = 0;
            Action count = () => changed++;
            MapCityStore.Changed += count;
            try
            {
                Assert.IsTrue(MapCityStore.TryApplyTrusted(agri));
            }
            finally
            {
                MapCityStore.Changed -= count;
            }

            Assert.AreEqual(1, changed);
            Assert.Greater(MapCityStore.Version, version);
            Assert.AreEqual("tr-04-agri", MapCityStore.HeadquartersOrFallback);
            Assert.IsTrue(MapCityStore.Current.IsHeadquarters("tr-04-agri"));
            Assert.IsTrue(MapCityStore.Current.IsOpen("ankara"), "an old city id reads the same city");

            MapCityStore.MarkError();
            Assert.IsTrue(MapCityStore.Current.Ready, "a failed read keeps the loaded state");
            MapCityStore.ClearTrusted();
            Assert.AreEqual("tr-06-ankara", MapCityStore.HeadquartersOrFallback);
            MapCityStore.MarkError();
            Assert.AreEqual(MapCityStateStatus.Error, MapCityStore.Current.Status);
        }

        [Test]
        public void Store_TakesOnlySyntheticOverrides()
        {
            Assert.IsTrue(ClientCityParser.TryParseState(State(), out var state));
            MapCityStore.Override(new MapCitySnapshot(MapCityStateStatus.Ready, state, false));
            Assert.IsFalse(MapCityStore.HasOverride, "a trusted-looking snapshot is not an override");
            MapCityStore.Override(MapCitySnapshot.Fixture(state));
            Assert.IsTrue(MapCityStore.HasOverride);
            Assert.IsTrue(MapCityStore.Current.Synthetic);
            Assert.AreEqual("tr-06-ankara", MapCityStore.HeadquartersOrFallback);
            MapCityStore.ClearOverride();
            Assert.IsFalse(MapCityStore.Current.Ready);
            Assert.AreEqual(MapCityStateStatus.Error, new MapCitySnapshot(MapCityStateStatus.Ready, null, false).Status, "Ready needs a state");
        }

        // ----- Read and commands -----

        [Test]
        public void Read_LoadsOnSignInRetriesSlowlyAndClearsOnSignOut()
        {
            ClientConnectionAuthorization.ApproveForTests();
            var reads = 0;
            var fail = true;
            var session = new ClientCitySession();
            session.SetInvokers((name, payload, completed, failed) =>
            {
                reads++;
                if (fail)
                    failed(new InvalidOperationException("offline"));
                else
                    completed(Envelope(State()));
            }, null);
            var now = 100d;
            MapCityStateRead.Clock = () => now;
            MapCityStateRead.UseSessionForTests(session);

            MapCityStateRead.HandleAuth(Uid, ReadyStatus());
            Assert.AreEqual(1, reads);
            Assert.AreEqual(MapCityStateStatus.Error, MapCityStore.Current.Status);
            Assert.IsFalse(MapCityStateRead.TryRefresh(), "not before RetrySeconds");
            Assert.AreEqual(1, reads);

            fail = false;
            now += MapCityStateRead.RetrySeconds;
            Assert.IsTrue(MapCityStateRead.TryRefresh());
            Assert.AreEqual(2, reads);
            Assert.IsTrue(MapCityStore.Current.Ready);
            Assert.IsFalse(MapCityStore.Current.Synthetic);
            Assert.AreEqual("tr-06-ankara", MapCityStore.Current.HeadquartersCityId);
            now += 1000d;
            Assert.IsFalse(MapCityStateRead.TryRefresh(), "loaded: nothing reads again by itself");

            MapCityStateRead.SignOut();
            Assert.IsFalse(MapCityStore.Current.Ready);
            Assert.AreEqual("tr-06-ankara", MapCityStore.HeadquartersOrFallback);
        }

        [Test]
        public void Commands_GoOutOnlyOnATrustedStateOncePerTapAndReadAgain()
        {
            BindLocal();
            ClientConnectionAuthorization.ApproveForTests();
            var reads = 0;
            var commands = 0;
            Func<Action<object>, Action<Exception>, int> answer = null;
            var session = new ClientCitySession();
            session.SetInvokers(
                (name, payload, completed, failed) =>
                {
                    reads++;
                    completed(Envelope(State()));
                },
                (name, request, completed, failed) =>
                {
                    commands++;
                    answer(completed, failed);
                });

            MapCityCommandOutcome outcome = default;
            MapCityCommands.UnlockCity("tr-04-agri", o => outcome = o);
            Assert.AreEqual(ClientCallableFault.MissingAuth, outcome.Fault, "not signed in");
            Assert.IsFalse(outcome.Sent);

            Assert.IsTrue(ClientCityParser.TryParseState(State(), out var fixture));
            MapCityStore.Override(MapCitySnapshot.Fixture(fixture));
            MapCityStateRead.UseSessionForTests(session);
            MapCityStateRead.HandleAuth(Uid, ReadyStatus());
            Assert.AreEqual(1, reads);
            // HandleAuth clears the override only on live reads; put it back to see a fixture refused.
            MapCityStore.Override(MapCitySnapshot.Fixture(fixture));
            MapCityCommands.UnlockCity("tr-04-agri", o => outcome = o);
            Assert.AreEqual(ClientCallableFault.Unconfigured, outcome.Fault, "a fixture never sends a command");
            MapCityStore.ClearOverride();

            MapCityCommands.UnlockCity("tr-99-nowhere", o => outcome = o);
            Assert.AreEqual(ClientCallableFault.NonRetryableCommand, outcome.Fault, "an unknown city");
            Assert.AreEqual(0, commands);
            Assert.AreEqual(0, MapCityCommands.Attempts);

            answer = (completed, failed) =>
            {
                failed(new ClientCommandException("LIVE_HOLD"));
                return 0;
            };
            MapCityCommands.UnlockCity("tr-04-agri", o => outcome = o);
            Assert.AreEqual(1, commands);
            Assert.IsTrue(outcome.LiveHold);
            Assert.AreEqual(1, reads, "a held command changes nothing: no read again");
            Assert.AreEqual(1, MapCityCommands.Attempts, "never retried");

            answer = (completed, failed) =>
            {
                completed(Envelope(UnlockResult()));
                return 0;
            };
            MapCityCommands.UnlockCity("tr-04-agri", o => outcome = o);
            Assert.AreEqual(2, commands);
            Assert.IsTrue(outcome.Ok);
            Assert.AreEqual("520000", outcome.Unlock.BalanceMinor);
            Assert.AreEqual(2, reads, "the backend took it: the state is read again");
            Assert.IsFalse(MapCityStore.Current.IsOpen("tr-04-agri"), "the client never opens a city by itself");

            Action<object> held = null;
            answer = (completed, failed) =>
            {
                held = completed;
                return 0;
            };
            MapCityCommands.SelectHeadquarters("tr-06-ankara", o => outcome = o);
            MapCityCommands.UnlockCity("tr-04-agri", o => outcome = o);
            Assert.AreEqual(ClientCallableFault.DuplicateInFlight, outcome.Fault, "one command at a time");
            Assert.AreEqual(3, commands);
            held(Envelope(HeadquartersResult()));
            Assert.IsTrue(outcome.Ok);
            Assert.AreEqual("tr-06-ankara", outcome.Headquarters.HeadquartersCityId);
            Assert.AreEqual(3, reads);
        }

        /// <summary>
        /// iOS simulator, clean guest (36ee2fe): Adana chosen, yet the Company card said "Merkez: Ankara" and the orange
        /// facility marker stayed on Ankara. Both read MapWarehouseStore, which the facility read feeds; that read ran
        /// once at setup's end (facilityCityId "ankara" before any headquarters) and never after selectHeadquarters,
        /// although getMyFacilityState then names the headquarters (CITY_UNLOCK_CONTRACT §6a).
        /// </summary>
        [Test]
        public void SelectHeadquarters_ReadsTheFacilityAgain_SoTheMapAndCompanyShowTheNewCity()
        {
            BindLocal();
            ClientConnectionAuthorization.ApproveForTests();
            MapFacilityWarehouseRead.ResetForTests();
            var citySession = new ClientCitySession();
            citySession.SetInvokers(
                (name, payload, completed, failed) => completed(Envelope(State())),
                (name, request, completed, failed) =>
                {
                    var result = HeadquartersResult();
                    result["headquartersCityId"] = "tr-01-adana";
                    completed(Envelope(result));
                });
            var facilityCity = "ankara";
            var facilityReads = 0;
            var facilitySession = new ClientFacilityReadSession();
            facilitySession.SetAsyncInvoker((callable, payload, completed, failed) =>
            {
                facilityReads++;
                var state = FacilityBuildFixtures.ReadyState();
                state["facilityCityId"] = facilityCity;
                completed(FacilityBuildFixtures.Envelope(state));
            });
            try
            {
                MapCityStateRead.UseSessionForTests(citySession);
                MapCityStateRead.HandleAuth(Uid, ReadyStatus());
                MapFacilityWarehouseRead.UseSessionForTests(facilitySession);
                MapFacilityWarehouseRead.HandleAuth(Uid, ReadyStatus());
                Assert.AreEqual(1, facilityReads);
                Assert.AreEqual(MapCityWarehouse.Owned, MapCityPanelModel.Warehouse(MapWarehouseStore.Current, "tr-06-ankara"),
                    "before the headquarters the facility read names Ankara");

                facilityCity = "tr-01-adana";
                MapCityCommandOutcome outcome = default;
                MapCityCommands.SelectHeadquarters("tr-01-adana", o => outcome = o);
                Assert.IsTrue(outcome.Ok, outcome.Fault + " " + outcome.DetailsCode);

                Assert.AreEqual(2, facilityReads, "the backend moved the facility to the headquarters: read it again, once");
                Assert.AreEqual(MapCityWarehouse.Owned, MapCityPanelModel.Warehouse(MapWarehouseStore.Current, "tr-01-adana"));
                Assert.AreEqual(MapCityWarehouse.None, MapCityPanelModel.Warehouse(MapWarehouseStore.Current, "tr-06-ankara"),
                    "no facility left on Ankara");
            }
            finally
            {
                MapFacilityWarehouseRead.ResetForTests();
            }
        }

        // ----- Fixtures -----

        static void AssertRejects(Action<Dictionary<string, object>> breakIt, string label)
        {
            var state = State();
            breakIt(state);
            Assert.IsFalse(ClientCityParser.TryParseState(state, out _), label);
        }

        static Dictionary<string, object> Row(Dictionary<string, object> state, int index)
        {
            return (Dictionary<string, object>)((List<object>)state["cities"])[index];
        }

        static Dictionary<string, object> State()
        {
            return new Dictionary<string, object>
            {
                { "headquartersCityId", "tr-06-ankara" },
                { "rulesVersion", "city_unlock_v1" },
                { "currency", "LGC" },
                { "scale", 2L },
                {
                    "cities", new List<object>
                    {
                        City("tr-06-ankara", true, null, null, null, false, null, false),
                        City("tr-71-kirikkale", true, 1L, "620000", 2L, true, "155000", false),
                        City("tr-18-cankiri", true, 1L, "620000", 2L, true, "155000", true),
                        City("tr-04-agri", false, 4L, "2480000", 8L, false, "620000", false)
                    }
                }
            };
        }

        static Dictionary<string, object> City(string id, bool open, object ring, object price, object level, bool free, object bonus, bool paid)
        {
            return new Dictionary<string, object>
            {
                { "cityId", id },
                { "open", open },
                { "ring", ring },
                { "price", price },
                { "requiredLevel", level },
                { "freeNeighbour", free },
                { "firstDeliveryBonus", bonus },
                { "firstDeliveryBonusPaid", paid }
            };
        }

        static Dictionary<string, object> HeadquartersResult()
        {
            return new Dictionary<string, object>
            {
                { "headquartersCityId", "tr-06-ankara" },
                { "openedCityIds", new List<object> { "tr-06-ankara", "tr-71-kirikkale", "tr-18-cankiri" } },
                { "freeNeighbourCityIds", new List<object> { "tr-71-kirikkale", "tr-18-cankiri" } }
            };
        }

        static Dictionary<string, object> UnlockResult()
        {
            return new Dictionary<string, object>
            {
                { "cityId", "tr-04-agri" },
                { "price", "2480000" },
                { "balance", "520000" },
                { "currency", "LGC" },
                { "scale", 2L }
            };
        }

        static Dictionary<string, object> Envelope(object result)
        {
            return new Dictionary<string, object>
            {
                { "protocolVersion", 1L },
                { "serverTime", "2026-12-21T10:00:00.000Z" },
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
