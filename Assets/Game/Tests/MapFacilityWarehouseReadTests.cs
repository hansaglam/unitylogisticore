using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Map;
using NUnit.Framework;
using F = LogistiCore.Tests.FacilityBuildFixtures;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The map's warehouse is the player's facility (getMyFacilityState.facilityCityId, the city the backend's warehouse
    /// bonus reads). Before this read the store was never fed after sign-in, so the city panel always said
    /// "Warehouse status isn't loaded".
    /// </summary>
    public sealed class MapFacilityWarehouseReadTests
    {
        const string Uid = "uid-a";

        [SetUp]
        public void SetUp()
        {
            FirebaseClient.ResetForTests();
            ClientConnectionAuthorization.ResetForTests();
            ClientJobsRuntime.ResetForTests();
            MapWarehouseStore.ClearOverride();
            MapFacilityWarehouseRead.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            SetUp();
        }

        [Test]
        public void ReadyFacilityInAnkara_IsTheOwnedWarehouse_ForTheNewAndLegacyCityIds()
        {
            ClientConnectionAuthorization.ApproveForTests();
            var calls = new List<string>();
            var applied = 0;
            MapFacilityWarehouseRead.Applied += () => applied++;
            UseSession(calls, (completed, _) => completed(F.Envelope(F.ReadyState())));

            Assert.AreEqual(MapCityWarehouse.Unknown, MapCityPanelModel.Warehouse(MapWarehouseStore.Current, "tr-06-ankara"),
                "nothing read yet");
            MapFacilityWarehouseRead.HandleAuth(Uid, ReadyStatus());

            CollectionAssert.AreEqual(new[] { ClientFacilityCallables.GetMyFacilityState }, calls);
            Assert.AreEqual(1, applied, "the city panel repaints when the read lands");
            var snapshot = MapWarehouseStore.Current;
            Assert.AreEqual(MapWarehouseStatus.Ready, snapshot.Status);
            Assert.IsFalse(snapshot.Synthetic);
            Assert.AreEqual(1, snapshot.OwnedCount);
            Assert.AreEqual(MapCityWarehouse.Owned, MapCityPanelModel.Warehouse(snapshot, "tr-06-ankara"), "facility 'ankara' = catalog tr-06-ankara");
            Assert.AreEqual(MapCityWarehouse.Owned, MapCityPanelModel.Warehouse(snapshot, "ankara"));
            Assert.AreEqual(MapCityWarehouse.None, MapCityPanelModel.Warehouse(snapshot, "tr-34-istanbul"));

            MapFacilityWarehouseRead.HandleAuth(Uid, ReadyStatus());
            Assert.AreEqual(1, calls.Count, "one read per sign-in");
        }

        [Test]
        public void FacilityNotReady_IsNoWarehouse()
        {
            ClientConnectionAuthorization.ApproveForTests();
            var calls = new List<string>();
            UseSession(calls, (completed, _) => completed(F.Envelope(F.Map(
                "hasCompany", true, "economyReady", true, "facilityReady", false, "currency", "LGC", "scale", 2L))));

            MapFacilityWarehouseRead.HandleAuth(Uid, ReadyStatus());

            Assert.AreEqual(MapWarehouseStatus.Empty, MapWarehouseStore.Current.Status);
            Assert.AreEqual(MapCityWarehouse.None, MapCityPanelModel.Warehouse(MapWarehouseStore.Current, "tr-06-ankara"));
        }

        [Test]
        public void FailedRead_StaysUnknown_AndTheNextRefreshReadsAgain()
        {
            ClientConnectionAuthorization.ApproveForTests();
            var calls = new List<string>();
            var fail = true;
            UseSession(calls, (completed, failed) =>
            {
                if (fail)
                    failed(new Exception("server"));
                else
                    completed(F.Envelope(F.ReadyState()));
            });

            MapFacilityWarehouseRead.HandleAuth(Uid, ReadyStatus());
            Assert.AreEqual(MapWarehouseStatus.Error, MapWarehouseStore.Current.Status);
            Assert.AreEqual(MapCityWarehouse.Unknown, MapCityPanelModel.Warehouse(MapWarehouseStore.Current, "tr-06-ankara"));

            fail = false;
            MapFacilityWarehouseRead.TryRefresh();
            Assert.AreEqual(2, calls.Count);
            Assert.AreEqual(MapCityWarehouse.Owned, MapCityPanelModel.Warehouse(MapWarehouseStore.Current, "tr-06-ankara"));
        }

        /// <summary>
        /// Owner's Play at c21851b: Merkez said "—" while signed in, and the emulator saw no getMyFacilityState. The
        /// read had a retry (TryRefresh) that nothing called; the Company screen's "Try again" (and its showing, and
        /// the map's panel reads) now call it.
        /// </summary>
        [Test]
        public void SignInReadFails_CompanyTryAgain_ReadsTheFacilityAgain()
        {
            ClientConnectionAuthorization.ApproveForTests();
            var calls = new List<string>();
            var fail = true;
            UseSession(calls, (completed, failed) =>
            {
                if (fail)
                    failed(new Exception("server"));
                else
                    completed(F.Envelope(F.ReadyState()));
            });
            MapFacilityWarehouseRead.HandleAuth(Uid, ReadyStatus());
            Assert.AreEqual(MapWarehouseStatus.Error, MapWarehouseStore.Current.Status);

            fail = false;
            var host = new UnityEngine.GameObject("CompanyShellTest");
            try
            {
                host.AddComponent<LogistiCore.UI.CompanyShell>().Retry();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }

            Assert.AreEqual(2, calls.Count, "Try again read the facility again");
            Assert.AreEqual(MapCityWarehouse.Owned, MapCityPanelModel.Warehouse(MapWarehouseStore.Current, "tr-06-ankara"));
        }

        [Test]
        public void WithoutApproval_OrAfterSignOut_NothingIsRead_AndTheStoreIsClear()
        {
            var calls = new List<string>();
            UseSession(calls, (completed, _) => completed(F.Envelope(F.ReadyState())));
            MapFacilityWarehouseRead.HandleAuth(Uid, ReadyStatus());
            Assert.AreEqual(0, calls.Count, "no approved connection, no read");

            ClientConnectionAuthorization.ApproveForTests();
            MapFacilityWarehouseRead.HandleAuth(Uid, ReadyStatus());
            Assert.AreEqual(MapWarehouseStatus.Ready, MapWarehouseStore.Current.Status);

            MapFacilityWarehouseRead.HandleAuth("", ReadyStatus());
            Assert.IsFalse(MapWarehouseStore.TryHeld(out _), "sign-out drops the player's warehouse");
        }

        /// <summary>
        /// Device run of b2eae55: the sign-in read ran before first setup made the company and its facility, so it
        /// settled Empty; TryRefresh only retries an Error, so nothing read the provisioned facility again. First setup
        /// now asks RequestTrustedRefresh when it is done.
        /// </summary>
        [Test]
        public void ReadBeforeTheCompany_IsReadAgainOnlyByATrustedRefresh()
        {
            ClientConnectionAuthorization.ApproveForTests();
            var calls = new List<string>();
            var provisioned = false;
            UseSession(calls, (completed, _) => completed(provisioned
                ? F.Envelope(F.ReadyState())
                : F.Envelope(F.Map("hasCompany", false, "economyReady", false, "facilityReady", false))));

            MapFacilityWarehouseRead.HandleAuth(Uid, ReadyStatus());
            Assert.AreEqual(MapWarehouseStatus.Empty, MapWarehouseStore.Current.Status, "no company yet");

            provisioned = true;
            MapFacilityWarehouseRead.TryRefresh();
            Assert.AreEqual(1, calls.Count, "the root cause: TryRefresh does not read a settled Empty again");

            MapFacilityWarehouseRead.RequestTrustedRefresh();
            Assert.AreEqual(2, calls.Count);
            Assert.AreEqual(MapCityWarehouse.Owned, MapCityPanelModel.Warehouse(MapWarehouseStore.Current, "tr-06-ankara"));
        }

        [Test]
        public void TrustedRefresh_DuringARead_ReadsOnceMore()
        {
            ClientConnectionAuthorization.ApproveForTests();
            var calls = new List<string>();
            Action<object> pending = null;
            UseSession(calls, (completed, _) => pending = completed);

            MapFacilityWarehouseRead.HandleAuth(Uid, ReadyStatus());
            Assert.AreEqual(1, calls.Count);
            MapFacilityWarehouseRead.RequestTrustedRefresh();
            Assert.AreEqual(1, calls.Count, "one read at a time");
            pending(F.Envelope(F.Map("hasCompany", false, "economyReady", false, "facilityReady", false)));
            Assert.AreEqual(2, calls.Count, "the answer may predate the change: one more read");
            pending(F.Envelope(F.ReadyState()));
            Assert.AreEqual(2, calls.Count);
            Assert.AreEqual(MapWarehouseStatus.Ready, MapWarehouseStore.Current.Status);
        }

        [Test]
        public void FromFacility_UnknownCity_IsNoWarehouse()
        {
            Assert.AreEqual(MapWarehouseStatus.Empty, MapFacilityWarehouseRead.FromFacility(null).Status);
            var state = F.ReadyState();
            state["facilityCityId"] = "atlantis";
            Assert.IsTrue(ClientFacilityParser.TryParseState(state, F.ServerTime, out var parsed));
            Assert.AreEqual(MapWarehouseStatus.Empty, MapFacilityWarehouseRead.FromFacility(parsed).Status);
        }

        static void UseSession(List<string> calls, Action<Action<object>, Action<Exception>> answer)
        {
            var session = new ClientFacilityReadSession();
            session.SetAsyncInvoker((callable, payload, completed, failed) =>
            {
                calls.Add(callable);
                answer(completed, failed);
            });
            MapFacilityWarehouseRead.UseSessionForTests(session);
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
