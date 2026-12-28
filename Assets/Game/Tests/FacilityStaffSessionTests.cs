using System;
using System.Collections;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The signed-in company's staff: the server's prices and limits, one command per tap, the staff read deciding after a
    /// lost answer, and the panel's loading, failed and empty states without demo data.
    /// </summary>
    public sealed class FacilityStaffSessionTests
    {
        const string Worker = "st_aaaaaaaaaaaaaaaaaaaaaaaa";
        const string Hired = "st_bbbbbbbbbbbbbbbbbbbbbbbb";

        readonly List<IReadOnlyDictionary<string, object>> _sent = new List<IReadOnlyDictionary<string, object>>();
        readonly List<string> _callables = new List<string>();
        readonly List<Action> _held = new List<Action>();
        Action<object> _answer;
        Action<Exception> _fail;
        bool _hold;
        bool _readFails;
        bool _ready;
        int _reads;
        int _seq;
        List<string> _staff;
        ClientEnvironmentSettings _settings;
        FacilityStaffResult _result;
        int _results;
        Scene _scene;

        [SetUp]
        public void SetUp()
        {
            FirebaseClient.ResetForTests();
            ClientConnectionAuthorization.ResetForTests();
            ClientJobsRuntime.ResetForTests();
            ClientConnectionAuthorization.ApproveForTests();
            _sent.Clear();
            _callables.Clear();
            _held.Clear();
            _answer = null;
            _fail = null;
            _hold = _readFails = false;
            _ready = true;
            _reads = _results = 0;
            _seq = 4;
            _staff = new List<string> { Worker };
            _settings = OfflineEarningsTests.BindEmulator();
            _scene = TestScenes.NewAdditive();
        }

        [TearDown]
        public void TearDown()
        {
            ClientJobsRuntime.ResetForTests();
            ClientConnectionAuthorization.ResetForTests();
            FirebaseClient.ResetForTests();
            UnityEngine.Object.DestroyImmediate(_settings);
            if (_scene.IsValid() && _scene.isLoaded)
                EditorSceneManager.CloseScene(_scene, true);
        }

        FacilityStaffSessionSource Source()
        {
            var session = new ClientStaffSession();
            session.SetInvokers((name, payload, ok, fail) =>
            {
                _reads++;
                void Reply()
                {
                    if (_readFails)
                        fail(new TimeoutException());
                    else
                        ok(OfflineEarningsTests.Envelope(name == ClientStaffCallables.GetMyStaff ? Staff() : Options()));
                }

                if (_hold)
                    _held.Add(Reply);
                else
                    Reply();
            }, (name, request, ok, fail) =>
            {
                _callables.Add(name);
                _sent.Add(request);
                _answer = ok;
                _fail = fail;
            });
            return new FacilityStaffSessionSource(session, OfflineEarningsTests.Ready, () => true);
        }

        void Done(FacilityStaffResult result)
        {
            _result = result;
            _results++;
        }

        [Test]
        public void Roster_IsTheServers()
        {
            var source = Source();
            Assert.IsFalse(source.IsDemo);
            source.Refresh();
            Assert.AreEqual(2, _reads);
            Assert.IsTrue(source.TryGetRoster(out var roster));
            Assert.AreEqual(1, roster.TotalHired);
            Assert.AreEqual(4, roster.StaffSeq);
            Assert.AreEqual("31000", roster.Employees[0].SalaryPerHour);
            Assert.AreEqual(4, roster.Employees[0].Effects.PrepLoadsPerHour);
            Assert.AreEqual("310000", roster.Roles[0].Options[0].HirePrice);
            Assert.IsTrue(roster.Roles[0].Options[0].CanHire);
            Assert.AreEqual(FacilityStaffRoles.BlockedLocked, roster.Roles[1].Options[0].BlockedReason);
            Assert.IsTrue(roster.Roles[1].Options[0].Effects.OfflineCapBonus);
        }

        [Test]
        public void Hire_SendsOnlyRoleLevelAndSeq_ThenReadsAgain()
        {
            var source = Source();
            source.Refresh();
            source.Hire(FacilityStaffRoles.Worker, 1, Done);
            Assert.IsFalse(source.CommandsAvailable, "one at a time");
            Assert.AreEqual(1, _sent.Count);
            var payload = (IReadOnlyDictionary<string, object>)_sent[0]["payload"];
            Assert.AreEqual(3, payload.Count);
            Assert.AreEqual(FacilityStaffRoles.Worker, payload["role"]);
            Assert.AreEqual(1, payload["level"]);
            Assert.AreEqual(4, payload["staffSeq"]);
            Assert.AreEqual(0, _results);

            Apply();
            _answer(OfflineEarningsTests.Envelope(OfflineEarningsTests.Map(
                "staffId", Hired, "role", FacilityStaffRoles.Worker, "level", 1, "staffSeq", 5)));
            Assert.IsTrue(_result.Ok);
            Assert.AreEqual(4, _reads, "staff and options are read again");
            source.TryGetRoster(out var roster);
            Assert.AreEqual(2, roster.TotalHired);
            Assert.AreEqual(1, _sent.Count);
        }

        [Test]
        public void ALostHire_ThatWasApplied_IsASuccess()
        {
            var source = Source();
            source.Refresh();
            source.Hire(FacilityStaffRoles.Worker, 1, Done);
            _hold = true;
            _fail(new TimeoutException());
            Assert.AreEqual(0, _results, "the staff is read before anything is said");
            Assert.IsFalse(source.CommandsAvailable);
            Apply();
            Release();
            Assert.AreEqual(1, _results);
            Assert.IsTrue(_result.Ok);
            Assert.AreEqual(1, _sent.Count);
        }

        [Test]
        public void ALostHire_ThatWasNotApplied_KeepsItsKeyForTheSameTap()
        {
            var source = Source();
            source.Refresh();
            source.Hire(FacilityStaffRoles.Worker, 1, Done);
            _fail(new TimeoutException());
            Assert.IsFalse(_result.Ok);
            Assert.AreEqual(OpsContent.ClaimLost, _result.MessageKey);
            Assert.AreEqual(1, _sent.Count, "never repeated on its own");

            source.Hire(FacilityStaffRoles.Worker, 1, Done);
            Assert.AreEqual(2, _sent.Count);
            Assert.AreEqual(_sent[0]["idempotencyKey"], _sent[1]["idempotencyKey"]);
        }

        [Test]
        public void AfterALostTap_AnotherIntentOrAChangedStaffHasANewKey()
        {
            var source = Source();
            source.Refresh();
            source.Hire(FacilityStaffRoles.Worker, 1, Done);
            _fail(new TimeoutException());
            source.Fire(Worker, Done);
            Assert.AreNotEqual(_sent[0]["idempotencyKey"], _sent[1]["idempotencyKey"]);
            _fail(new TimeoutException());

            _seq = 9;
            source.Refresh();
            source.Fire(Worker, Done);
            Assert.AreNotEqual(_sent[1]["idempotencyKey"], _sent[2]["idempotencyKey"]);
            Assert.AreEqual(9, ((IReadOnlyDictionary<string, object>)_sent[2]["payload"])["staffSeq"]);
        }

        [Test]
        public void ALostFire_ThatWasApplied_IsASuccess_AndStaleIsSaid()
        {
            var source = Source();
            source.Refresh();
            source.Fire(Worker, Done);
            Assert.AreEqual(ClientStaffCallables.FireStaff, _callables[0]);
            Assert.AreEqual(2, ((IReadOnlyDictionary<string, object>)_sent[0]["payload"]).Count);
            _staff.Clear();
            _seq = 5;
            _fail(new TimeoutException());
            Assert.IsTrue(_result.Ok);

            source.Hire(FacilityStaffRoles.Worker, 1, Done);
            _seq = 7;
            _fail(new ClientCommandException("STAFF_STALE"));
            Assert.AreEqual("STAFF_STALE", _result.ErrorCode);
            source.TryGetRoster(out var roster);
            Assert.AreEqual(7, roster.StaffSeq, "read again after the refusal");
        }

        [Test]
        public void LiveHold_ReadsNothing()
        {
            var source = Source();
            source.Refresh();
            source.Hire(FacilityStaffRoles.Worker, 1, Done);
            _fail(new ClientCommandException("LIVE_HOLD"));
            Assert.AreEqual("LIVE_HOLD", _result.ErrorCode);
            Assert.AreEqual(2, _reads);
            Assert.IsTrue(source.CommandsAvailable);
        }

        [UnityTest]
        public IEnumerator Panel_ShowsLoading_ThenFailedWithRetry_ThenNoStaff()
        {
            MapSceneSetup.EnsureLocalization();
            var shell = FacilityShell.Ensure(_scene);
            shell.BuildIfNeeded();
            shell.Apply(844f, 390f, new Rect(0f, 0f, 844f, 390f));
            var panel = shell.StaffPanel;
            _hold = true;
            _readFails = true;
            panel.Bind(Source());
            Assert.IsTrue(panel.Open());
            for (var i = 0; i < 300 && panel.TitleText.Length == 0; i++)
            {
                panel.Refresh();
                yield return null;
            }

            Assert.AreEqual(string.Empty, panel.DemoText, "no demo mark and no demo rows");
            Assert.AreEqual(0, panel.EmployeeRows);
            Assert.IsTrue(Shows(panel, OpsContent.StaffLoading));
            Assert.IsFalse(panel.EmptyAction.gameObject.activeSelf);

            Release();
            panel.Refresh();
            Assert.IsFalse(Shows(panel, OpsContent.StaffLoading));
            Assert.IsTrue(Shows(panel, OpsContent.StaffUnavailable));
            Assert.IsTrue(panel.EmptyAction.gameObject.activeSelf);

            _hold = _readFails = false;
            _staff.Clear();
            panel.EmptyAction.onClick.Invoke();
            panel.Refresh();
            Assert.Greater(panel.RoleCards, 0, "nobody hired yet: the roles to hire");
            Assert.IsFalse(panel.EmptyAction.gameObject.activeSelf);
            Assert.IsFalse(Shows(panel, OpsContent.StaffUnavailable));
        }

        [Test]
        public void NotReady_HasNoRosterAndNothingToSend()
        {
            _ready = false;
            var source = Source();
            source.Refresh();
            Assert.IsFalse(source.TryGetRoster(out _));
            source.Hire(FacilityStaffRoles.Worker, 1, Done);
            Assert.IsFalse(_result.Ok);
            Assert.AreEqual(0, _sent.Count);
        }

        static bool Shows(FacilityStaffPanel panel, string key)
        {
            var copy = FacilityHud.Lookup(OpsContent.Table, key);
            foreach (var text in panel.Texts)
            {
                if (text.gameObject.activeInHierarchy && text.text == copy)
                    return true;
            }

            return false;
        }

        void Apply()
        {
            _staff.Add(Hired);
            _seq++;
        }

        void Release()
        {
            _hold = false;
            var held = _held.ToArray();
            _held.Clear();
            foreach (var reply in held)
                reply();
        }

        Dictionary<string, object> Staff()
        {
            if (!_ready)
                return OfflineEarningsTests.Map("hasCompany", true, "economyReady", true, "staffReady", false);
            var people = new object[_staff.Count];
            for (var i = 0; i < people.Length; i++)
                people[i] = OfflineEarningsTests.Map("staffId", _staff[i], "role", FacilityStaffRoles.Worker, "level", 1,
                    "salaryPerHour", "31000", "effects", OfflineEarningsTests.Map("prepLoadsPerHour", 4), "hiredAt", "2026-12-23T09:00:00.000Z");
            return OfflineEarningsTests.Map("staffReady", true, "staffSeq", _seq, "employees", people, "totalHired", people.Length,
                "maxStaffTotal", 16, "totals", OfflineEarningsTests.Map("salaryPerHour", "31000", "offlineCapBonus", false),
                "currency", "LGC", "scale", 2);
        }

        Dictionary<string, object> Options()
        {
            if (!_ready)
                return OfflineEarningsTests.Map("staffReady", false);
            return OfflineEarningsTests.Map("staffReady", true, "roles", new object[]
            {
                OfflineEarningsTests.Map("role", FacilityStaffRoles.Worker, "hired", _staff.Count, "limit", 2, "options", new object[]
                {
                    OfflineEarningsTests.Map("level", 1, "requiredLevel", 2, "hirePrice", "310000", "salaryPerHour", "31000",
                        "effects", OfflineEarningsTests.Map("prepLoadsPerHour", 4), "canHire", true, "blockedReason", null)
                }),
                OfflineEarningsTests.Map("role", FacilityStaffRoles.Manager, "hired", 0, "limit", 1, "options", new object[]
                {
                    OfflineEarningsTests.Map("level", 1, "requiredLevel", 6, "hirePrice", "1500000", "salaryPerHour", "90000",
                        "effects", OfflineEarningsTests.Map("offlineCapBonus", 1), "canHire", false, "blockedReason", "locked")
                })
            });
        }
    }
}
