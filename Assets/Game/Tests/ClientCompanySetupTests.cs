using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// First-setup dispatch (owner, 22 Dec, second round): the requests, the flags read from the backend, the read
    /// session and the details code of a rejection. Engine-free.
    /// </summary>
    public sealed class ClientCompanySetupPureTests
    {
        [SetUp]
        public void SetUp()
        {
            ClientConnectionAuthorization.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            ClientConnectionAuthorization.ResetForTests();
        }

        internal static Dictionary<string, object> Envelope(object result)
        {
            return new Dictionary<string, object>
            {
                { "protocolVersion", 1L },
                { "serverTime", "2026-12-22T10:00:00.000Z" },
                { "result", result }
            };
        }

        internal static ClientBackendStatus Ready => new ClientBackendStatus(
            ClientBackendEnvironment.LocalEmulator, ClientConnectionDecision.ConnectToEmulator, ClientBackendPhase.Ready, "");

        [Test]
        public void Callables_AreTheFourReadsAndTheFourCommands()
        {
            foreach (var read in new[] { "getMyStart", "getMyCompanyState", "getMyFleetState", "getMyFacilityState" })
            {
                Assert.IsTrue(ClientSetupCallables.IsRead(read), read);
                Assert.IsFalse(ClientSetupCallables.IsCommand(read), read);
            }

            foreach (var command in new[] { "createCompany", "initializeCompanyEconomy", "provisionCompanyStarterFleet", "provisionCompanyStarterFacility" })
            {
                Assert.IsTrue(ClientSetupCallables.IsCommand(command), command);
                Assert.IsTrue(ClientCommandAuthorization.IsEmulatorFirstRunCallable(command), command + " is in the emulator allowance");
            }

            Assert.IsFalse(ClientSetupCallables.IsCommand("selectHeadquarters"), "the city session sends it");
            Assert.IsTrue(ClientSetupCallables.IsCommand("renameCompany"), "2 Jan 2027: the name can be changed later");
            Assert.IsFalse(ClientCommandAuthorization.IsEmulatorFirstRunCallable("renameCompany"), "not a setup step");
            var rename = ClientSetupRequests.CommandRequest("renameCompany", "k_9", " Anka ");
            Assert.IsTrue(ClientSetupRequests.TryValidateCommandRequest("renameCompany", rename));
            Assert.AreEqual("Anka", ((Dictionary<string, object>)rename["payload"])["name"]);
            Assert.IsFalse(ClientSetupCallables.IsCommand("unlockCity"));
            Assert.IsFalse(ClientSetupCallables.IsCommand(null));
        }

        [Test]
        public void Start_IsTakenApart_AndNeedsTheIdentityAndTheCompany()
        {
            var identity = new Dictionary<string, object> { { "playerId", "uid-1" }, { "schemaVersion", 1L }, { "identityStatus", "active" } };
            var none = new Dictionary<string, object> { { "hasCompany", false } };
            var start = new Dictionary<string, object> { { "identity", identity }, { "company", none }, { "fleet", null }, { "facility", null } };
            Assert.IsTrue(ClientSetupParser.TryStart(start, out var company, out var fleet, out var facility));
            Assert.AreSame(none, company);
            Assert.IsNull(fleet);
            Assert.IsNull(facility);
            start["fleet"] = none;
            Assert.IsTrue(ClientSetupParser.TryStart(start, out _, out fleet, out _));
            Assert.AreSame(none, fleet);
            foreach (var part in new[] { "identity", "company" })
            {
                var broken = new Dictionary<string, object>(start) { [part] = null };
                Assert.IsFalse(ClientSetupParser.TryStart(broken, out _, out _, out _), part);
            }

            Assert.IsFalse(ClientSetupParser.TryStart(null, out _, out _, out _));
            Assert.IsFalse(ClientSetupParser.TryStart(identity, out _, out _, out _), "another read's answer");
        }

        [Test]
        public void CreateCompany_SendsTheTrimmedNameOnly_TheOthersAnEmptyPayload()
        {
            var create = ClientSetupRequests.CommandRequest("createCompany", "setup_key_1", "  Yıldız  Lojistik \t");
            Assert.IsTrue(ClientSetupRequests.TryValidateCommandRequest("createCompany", create));
            var payload = (Dictionary<string, object>)create["payload"];
            Assert.AreEqual(1, payload.Count);
            Assert.AreEqual("Yıldız  Lojistik", payload["name"], "trimmed only: the server normalizes inner spaces");
            Assert.AreEqual("setup_key_1", create["idempotencyKey"]);
            Assert.AreEqual(ClientProtocol.Version, create["protocolVersion"]);

            foreach (var command in new[] { "initializeCompanyEconomy", "provisionCompanyStarterFleet", "provisionCompanyStarterFacility" })
            {
                var request = ClientSetupRequests.CommandRequest(command, "setup_key_2", "ignored");
                Assert.IsTrue(ClientSetupRequests.TryValidateCommandRequest(command, request), command);
                Assert.AreEqual(0, ((Dictionary<string, object>)request["payload"]).Count, command);
            }

            // The client never judges the name: a short or odd one still goes, the server says why it is refused.
            Assert.IsTrue(ClientSetupRequests.TryValidateCommandRequest("createCompany", ClientSetupRequests.CommandRequest("createCompany", "k_3", "")));
            Assert.IsTrue(ClientSetupRequests.TryValidateCommandRequest("createCompany", ClientSetupRequests.CommandRequest("createCompany", "k_4", "A!")));
        }

        [Test]
        public void CommandRequests_RefuseAnythingOutsideTheContract()
        {
            Assert.IsFalse(ClientSetupRequests.TryValidateCommandRequest("selectHeadquarters", ClientSetupRequests.CommandRequest("createCompany", "k_1", "Ad")));
            Assert.IsFalse(ClientSetupRequests.TryValidateCommandRequest("createCompany", ClientSetupRequests.CommandRequest("createCompany", "bad key!", "Ad")));
            Assert.IsFalse(ClientSetupRequests.TryValidateCommandRequest("createCompany", ClientSetupRequests.CommandRequest("createCompany", "k_1", new string('a', 513))));
            var extra = ClientSetupRequests.CommandRequest("initializeCompanyEconomy", "k_1", "");
            ((Dictionary<string, object>)extra["payload"])["configVersion"] = "x";
            Assert.IsFalse(ClientSetupRequests.TryValidateCommandRequest("initializeCompanyEconomy", extra), "no selector from the client");
            var uid = ClientSetupRequests.CommandRequest("createCompany", "k_1", "Ad Lojistik");
            ((Dictionary<string, object>)uid["payload"])["uid"] = "someone";
            Assert.IsFalse(ClientSetupRequests.TryValidateCommandRequest("createCompany", uid));
            Assert.IsFalse(ClientSetupRequests.TryValidateCommandRequest("createCompany", null));

            Assert.IsTrue(ClientSetupRequests.TryValidateReadRequest(ClientSetupRequests.ReadRequest()));
            var read = ClientSetupRequests.ReadRequest();
            read["limit"] = 5;
            Assert.IsFalse(ClientSetupRequests.TryValidateReadRequest(read));
        }

        [Test]
        public void Parser_ReadsTheCompanyAndTheReadyFlags()
        {
            Assert.IsTrue(ClientSetupParser.TryCompany(new Dictionary<string, object> { { "hasCompany", false } }, out var has, out var economy, out var name));
            Assert.IsFalse(has);
            Assert.IsFalse(economy);
            Assert.AreEqual("", name);

            var company = new Dictionary<string, object>
            {
                { "hasCompany", true }, { "companyId", "co_1" }, { "name", "Yıldız Lojistik" },
                { "bootstrapStatus", "foundation_pending_economy" }, { "economyReady", false }
            };
            Assert.IsTrue(ClientSetupParser.TryCompany(company, out has, out economy, out name));
            Assert.IsTrue(has);
            Assert.IsFalse(economy);
            Assert.AreEqual("Yıldız Lojistik", name);
            company["economyReady"] = true;
            Assert.IsTrue(ClientSetupParser.TryCompany(company, out _, out economy, out _));
            Assert.IsTrue(economy);
            Assert.IsFalse(ClientSetupParser.TryCompany("nope", out _, out _, out _));

            Assert.IsTrue(ClientSetupParser.TryReadyFlag(new Dictionary<string, object>
            {
                { "hasCompany", true }, { "economyReady", false }, { "starterFleetReady", false }, { "items", new List<object>() }
            }, "starterFleetReady", out var ready));
            Assert.IsFalse(ready);
            Assert.IsTrue(ClientSetupParser.TryReadyFlag(new Dictionary<string, object>
            {
                { "hasCompany", true }, { "economyReady", true }, { "facilityReady", true }
            }, "facilityReady", out ready));
            Assert.IsTrue(ready);
            Assert.IsTrue(ClientSetupParser.TryReadyFlag(new Dictionary<string, object> { { "hasCompany", false } }, "facilityReady", out ready));
            Assert.IsFalse(ready, "no company: nothing is ready");
            Assert.IsFalse(ClientSetupParser.TryReadyFlag(new Dictionary<string, object>
            {
                { "hasCompany", true }, { "economyReady", false }, { "facilityReady", true }
            }, "facilityReady", out _), "ready without an economy is malformed");
            Assert.IsFalse(ClientSetupParser.TryReadyFlag(new Dictionary<string, object>
            {
                { "hasCompany", true }, { "economyReady", true }, { "facilityReady", "yes" }
            }, "facilityReady", out _));
        }

        [Test]
        public void ReadSession_OneReadInFlight_AndNoNetworkWithoutApproval()
        {
            var session = new ClientCompanySetupSession();
            var calls = 0;
            Action<object> held = null;
            session.SetInvokers((name, payload, completed, failed) =>
            {
                calls++;
                Assert.IsTrue(ClientSetupRequests.TryValidateReadRequest(payload));
                held = completed;
            }, null);

            // No approved connection, whatever this machine's settings are: a refused Production connection opens
            // nothing, and the emulator gate never takes a Production status. (A Ready emulator status is approved in an
            // editor that has the local emulator settings.)
            var production = new ClientBackendStatus(
                ClientBackendEnvironment.Production, ClientConnectionDecision.Refused, ClientBackendPhase.Refused, "");
            ClientSetupReadOutcome outcome = default;
            session.ReadAsync("getMyCompanyState", production, true, o => outcome = o);
            Assert.AreEqual(ClientCallableFault.ConnectionHold, outcome.Fault, "no approved connection");
            Assert.AreEqual(0, calls);

            ClientConnectionAuthorization.ApproveForTests();
            session.ReadAsync("getMyCompanyState", Ready, false, o => outcome = o);
            Assert.AreEqual(ClientCallableFault.MissingAuth, outcome.Fault);
            session.ReadAsync("createCompany", Ready, true, o => outcome = o);
            Assert.AreEqual(ClientCallableFault.NonRetryableCommand, outcome.Fault, "a command is not a read");
            Assert.AreEqual(0, calls);

            session.ReadAsync("getMyCompanyState", Ready, true, o => outcome = o);
            Assert.AreEqual(1, calls);
            Assert.IsTrue(session.Reading);
            ClientSetupReadOutcome second = default;
            session.ReadAsync("getMyFleetState", Ready, true, o => second = o);
            Assert.AreEqual(ClientCallableFault.DuplicateInFlight, second.Fault);
            Assert.AreEqual(1, calls);

            held(Envelope(new Dictionary<string, object> { { "hasCompany", false } }));
            Assert.IsTrue(outcome.Ok);
            Assert.IsFalse(session.Reading);
            Assert.IsTrue(ClientSetupParser.TryCompany(outcome.Envelope.Result, out var has, out _, out _));
            Assert.IsFalse(has);
        }

        [Test]
        public void DetailsCode_IsTheBackendsCodeOrNothing()
        {
            Assert.AreEqual("COMPANY_NAME_TOO_SHORT", ClientSetupFunctionsInvoker.DetailsCode(new ClientCommandException("COMPANY_NAME_TOO_SHORT")));
            Assert.AreEqual("COMPANY_NAME_BLOCKED", ClientSetupFunctionsInvoker.DetailsCode(new AggregateException(new ClientCommandException("COMPANY_NAME_BLOCKED"))));
            Assert.AreEqual("", ClientSetupFunctionsInvoker.DetailsCode(new TimeoutException()));
            Assert.IsTrue(ClientSetupFunctionsInvoker.IsCode("COMPANY_NAME_INVALID_CHARACTERS"));
            Assert.IsFalse(ClientSetupFunctionsInvoker.IsCode("Internal error"));
            Assert.IsFalse(ClientSetupFunctionsInvoker.IsCode("internal"));
            Assert.IsFalse(ClientSetupFunctionsInvoker.IsCode(""));
            Assert.IsFalse(ClientSetupFunctionsInvoker.IsCode(null));
        }
    }

    /// <summary>The setup command session on a bound emulator connection (engine: ScriptableObject settings).</summary>
    public sealed class ClientCompanySetupSessionTests
    {
        ClientEnvironmentSettings _settings;

        [SetUp]
        public void SetUp()
        {
            FirebaseClient.ResetForTests();
            ClientConnectionAuthorization.ResetForTests();
            ClientJobsRuntime.ResetForTests();
            ClientSetupFunctionsInvoker.ResetForTests();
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
            ClientJobsRuntime.BindForTests(ClientCompanySetupPureTests.Ready, new ClientReadSession(), _settings);
        }

        [TearDown]
        public void TearDown()
        {
            ClientJobsRuntime.ResetForTests();
            FirebaseClient.ResetForTests();
            if (_settings != null)
                Object.DestroyImmediate(_settings);
            _settings = null;
        }

        [Test]
        public void Command_OneInvokeWithTheGivenKey_NeverRetried()
        {
            var calls = 0;
            IReadOnlyDictionary<string, object> sent = null;
            Action<Exception> fail = null;
            var session = new ClientCompanySetupSession();
            session.SetInvokers(null, (name, request, completed, failed) =>
            {
                calls++;
                sent = request;
                fail = failed;
            });

            ClientCommandOutcome outcome = default;
            session.CommandAsync("createCompany", "setup_create_1", " Yıldız Lojistik ", ClientCompanySetupPureTests.Ready, true, o => outcome = o);
            Assert.AreEqual(1, calls);
            Assert.IsTrue(session.Commanding);
            Assert.AreEqual("setup_create_1", sent["idempotencyKey"]);
            Assert.AreEqual("Yıldız Lojistik", ((IDictionary<string, object>)sent["payload"])["name"]);

            ClientCommandOutcome second = default;
            session.CommandAsync("initializeCompanyEconomy", "setup_economy_1", "", ClientCompanySetupPureTests.Ready, true, o => second = o);
            Assert.AreEqual(ClientCallableFault.DuplicateInFlight, second.Fault, "one command at a time");
            Assert.AreEqual(1, calls);

            fail(new ClientCommandException("COMPANY_NAME_TOO_SHORT"));
            Assert.IsFalse(outcome.Ok);
            Assert.AreEqual("COMPANY_NAME_TOO_SHORT", outcome.DetailsCode, "the reason reaches the name screen");
            Assert.AreEqual(1, calls, "never retried");
            Assert.AreEqual(1, session.CommandCount);
        }

        [Test]
        public void Command_LiveHoldAndTimeout_AreReported_NotRetried()
        {
            var calls = 0;
            var session = new ClientCompanySetupSession();
            session.SetInvokers(null, (name, request, completed, failed) =>
            {
                calls++;
                failed(calls == 1 ? (Exception)new ClientCommandException("LIVE_HOLD") : new TimeoutException());
            });

            ClientCommandOutcome outcome = default;
            session.CommandAsync("provisionCompanyStarterFleet", "setup_fleet_1", "", ClientCompanySetupPureTests.Ready, true, o => outcome = o);
            Assert.AreEqual(ClientCallableFault.ConnectionHold, outcome.Fault);
            Assert.AreEqual("LIVE_HOLD", outcome.DetailsCode);
            session.CommandAsync("provisionCompanyStarterFleet", "setup_fleet_1", "", ClientCompanySetupPureTests.Ready, true, o => outcome = o);
            Assert.AreEqual(ClientCallableFault.Timeout, outcome.Fault);
            Assert.AreEqual(2, calls, "one invoke per call, none added");
        }

        [Test]
        public void Command_Success_DeliversTheEnvelope()
        {
            var session = new ClientCompanySetupSession();
            session.SetInvokers(null, (name, request, completed, failed) =>
                completed(ClientCompanySetupPureTests.Envelope(new Dictionary<string, object> { { "economyReady", true } })));
            ClientCommandOutcome outcome = default;
            session.CommandAsync("initializeCompanyEconomy", "setup_economy_1", "", ClientCompanySetupPureTests.Ready, true, o => outcome = o);
            Assert.IsTrue(outcome.Ok);
            Assert.AreEqual(1, outcome.InvokeCount);
        }

        [Test]
        public void Command_WithoutAUser_OrUnknown_NeverGoesOut()
        {
            var calls = 0;
            var session = new ClientCompanySetupSession();
            session.SetInvokers(null, (name, request, completed, failed) => calls++);
            ClientCommandOutcome outcome = default;
            session.CommandAsync("createCompany", "setup_create_1", "Ad Lojistik", ClientCompanySetupPureTests.Ready, false, o => outcome = o);
            Assert.AreEqual(ClientCallableFault.MissingAuth, outcome.Fault);
            session.CommandAsync("selectHeadquarters", "setup_create_1", "", ClientCompanySetupPureTests.Ready, true, o => outcome = o);
            Assert.AreEqual("INVALID_ARGUMENT", outcome.DetailsCode);
            Assert.AreEqual(0, calls);
        }

        [Test]
        public void FunctionsInvoker_WithoutAFirebaseApp_HoldsTheCommand()
        {
            Exception error = null;
            ClientSetupFunctionsInvoker.Command("createCompany", ClientSetupRequests.CommandRequest("createCompany", "setup_create_1", "Ad Lojistik"),
                _ => Assert.Fail("no call"), e => error = e);
            Assert.IsInstanceOf<ClientCommandException>(error);
            Assert.AreEqual("LIVE_HOLD", ((ClientCommandException)error).DetailsCode);
            Assert.AreEqual(0, ClientSetupFunctionsInvoker.CommandCallAsyncAttempts);
        }
    }
}
