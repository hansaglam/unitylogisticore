using System;
using Firebase.Auth;
using UnityEngine;

namespace LogistiCore.Backend
{
    /// <summary>
    /// Binds Firebase Auth + a read-only session to MapJobsContractsRead.
    /// Commands use a separate session and are never auto-dispatched.
    /// </summary>
    public static class ClientJobsRuntime
    {
        static ClientEnvironmentSettings _settings;
        static ClientEnvironmentSettings _settingsOverride;
        static ClientReadAsyncInvoker _testAsyncInvoker;
        static ClientCommandAsyncInvoker _testCommandAsync;
        static ClientBackendStatus _status;
        static ClientReadSession _session;
        static ClientCommandSession _commands;
        static bool _liveAttached;
        static bool _authHooked;
        static FirebaseAuth _auth;
        static int _statusEvents;
        static int _authSubscriptions;

        public static ClientEnvironmentSettings Settings => _settings;
        public static bool LiveAttached => _liveAttached;

        /// <summary>
        /// Firebase itself says that nobody is signed in on this device (a new player, a deleted account, a sign-out). False
        /// until it knows: its state event comes only after the stored session is read, a null user before that says nothing.
        /// </summary>
        public static bool SignedOut { get; private set; }

        internal static bool AuthHooked => _authHooked;
        internal static int StatusEvents => _statusEvents;
        internal static int AuthSubscriptions => _authSubscriptions;
        internal static ClientReadSession Session => _session;
        internal static ClientCommandSession Commands => _commands;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Install()
        {
            ResetForTests();
            ListenAndReplay();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void EnterPlaySession()
        {
#if UNITY_EDITOR
            ClientReadLifecycleTrace.BeginSession();
#endif

            Map.MapJobsContractsRead.BeginPlaySession();
            Map.MapFleetStateRead.BeginPlaySession();
            Map.MapAcquisitionOffersRead.BeginPlaySession();
            Map.MapRoadDeliveriesRead.BeginPlaySession();
            Map.MapCompanyEconomyRead.BeginPlaySession();
            Map.MapFacilityWarehouseRead.BeginPlaySession();
            Map.MapCityStateRead.BeginPlaySession();
            Map.MapCompanySetup.BeginPlaySession();
            Map.MapJobsAccept.BeginPlaySession();
            Map.MapRoadEventsRead.BeginPlaySession();
            Map.MapDispatch.BeginPlaySession();
            Map.MapDeliveryClaim.BeginPlaySession();
            Map.MapRoadMoments.BeginPlaySession();
            Map.MapShopPurchase.BeginPlaySession();
            Map.MapPackPurchase.BeginPlaySession();
            Map.MapPackShopRead.BeginPlaySession();
            Map.OfflineEarnings.BeginPlaySession();
            Map.AdRewards.BeginPlaySession();
            ClientServerClock.Reset();
            _session = null;
            _commands = null;
            ListenAndReplay();
        }

        static void ListenAndReplay()
        {
            FirebaseClient.StatusChanged -= OnBackendStatus;
            FirebaseClient.StatusChanged += OnBackendStatus;
            OnBackendStatus(FirebaseClient.Current);
        }

        public static void ResetForTests()
        {
#if UNITY_EDITOR
            ClientReadLifecycleTrace.Reset();
#endif

            UnhookAuth();
            _settings = null;
            _settingsOverride = null;
            _testAsyncInvoker = null;
            _testCommandAsync = null;
            ClientFunctionsCommandInvoker.ResetForTests();
            ClientServerClock.ResetForTests();
            _status = default;
            _session = null;
            _commands = null;
            _liveAttached = false;
            _statusEvents = 0;
            _authSubscriptions = 0;
            Map.MapJobsContractsRead.ResetForTests();
            Map.MapFleetStateRead.ResetForTests();
            Map.MapAcquisitionOffersRead.ResetForTests();
            Map.MapRoadDeliveriesRead.ResetForTests();
            Map.MapCompanyEconomyRead.ResetForTests();
            Map.MapFacilityWarehouseRead.ResetForTests();
            Map.MapJobsAccept.ResetForTests();
            Map.MapDeliveryClaim.ResetForTests();
            Map.MapRoadMoments.ResetForTests();
            Map.MapShopPurchase.ResetForTests();
            Map.MapPackPurchase.ResetForTests();
            Map.MapPackShopRead.ResetForTests();
            Map.OfflineEarnings.ResetForTests();
            // NotifyAuth also reads getMyRoadEvents (dfaa95d); without this reset its uid and
            // 60 s refresh clock leaked from the previous test, so the read count depended on test order.
            Map.MapRoadEventsRead.ResetForTests();
            Map.MapCompanySetup.ResetForTests();
        }

        internal static void OverrideSettingsForTests(ClientEnvironmentSettings settings)
        {
            _settingsOverride = settings;
        }

        internal static void SetAsyncInvokerForTests(ClientReadAsyncInvoker invoker)
        {
            _testAsyncInvoker = invoker;
        }

        internal static void SetCommandInvokerForTests(ClientCommandInvoker invoker)
        {
            if (_commands == null)
                _commands = new ClientCommandSession();
            _commands.SetInvoker(invoker);
        }

        internal static void SetCommandAsyncInvokerForTests(ClientCommandAsyncInvoker invoker)
        {
            _testCommandAsync = invoker;
            if (_commands == null)
                _commands = new ClientCommandSession();
            _commands.SetAsyncInvoker(invoker);
        }

        internal static void InstallForTests()
        {
            UnhookAuth();
            _settings = null;
            _status = default;
            _session = null;
            _commands = null;
            _liveAttached = false;
            _statusEvents = 0;
            _authSubscriptions = 0;
            ListenAndReplay();
        }

        internal static void EnterPlaySessionForTests()
        {
            EnterPlaySession();
        }

        public static void BindForTests(
            ClientBackendStatus status,
            ClientReadSession session,
            ClientEnvironmentSettings settings)
        {
            UnhookAuth();
            _status = status;
            _session = session;
            _commands = new ClientCommandSession();
            _settings = settings;
            _liveAttached = ClientReadAuthorization.AllowsLiveReads(settings, status);
        }

        public static void NotifyAuth(string uid)
        {
            if (_session == null)
            {
                Map.MapJobsContractsRead.SignOut();
                Map.MapFleetStateRead.SignOut();
                Map.MapAcquisitionOffersRead.SignOut();
                Map.MapRoadDeliveriesRead.SignOut();
                Map.MapCompanyEconomyRead.SignOut();
                Map.MapFacilityWarehouseRead.SignOut();
                Map.MapCityStateRead.SignOut();
            Map.MapCompanySetup.SignOut();
                Map.MapJobsAccept.SignOut();
                Map.MapRoadEventsRead.SignOut();
                Map.MapDispatch.SignOut();
                Map.MapDeliveryClaim.SignOut();
                Map.MapRoadMoments.SignOut();
                Map.MapShopPurchase.SignOut();
                Map.MapPackShopRead.SignOut();
                Map.OfflineEarnings.SignOut();
                Map.AdRewards.SignOut();
                return;
            }

            if (_commands == null)
                _commands = new ClientCommandSession();
            Map.MapJobsContractsRead.HandleAuth(uid ?? "", _status, _session);
            Map.MapFleetStateRead.HandleAuth(uid ?? "", _status, _session);
            Map.MapAcquisitionOffersRead.HandleAuth(uid ?? "", _status, _session, _commands);
            Map.MapRoadDeliveriesRead.HandleAuth(uid ?? "", _status, _session);
            Map.MapCompanyEconomyRead.HandleAuth(uid ?? "", _status, _session);
            Map.MapFacilityWarehouseRead.HandleAuth(uid ?? "", _status);
            Map.MapCityStateRead.HandleAuth(uid ?? "", _status);
            // First setup (22 Dec): identity, company, economy, starter fleet and facility, in the contracts' order.
            Map.MapCompanySetup.HandleAuth(uid ?? "", _status);
            Map.MapJobsAccept.HandleAuth(uid ?? "", _status, _commands);
            Map.MapRoadEventsRead.HandleAuth(uid ?? "", _status, _session);
            Map.MapDispatch.HandleAuth(uid ?? "", _status, _commands);
            Map.MapDeliveryClaim.HandleAuth(uid ?? "", _status, _commands);
            Map.MapRoadMoments.HandleAuth(uid ?? "", _status, _commands);
            Map.MapShopPurchase.HandleAuth(uid ?? "", _status, _commands);
            Map.MapPackShopRead.HandleAuth(uid ?? "", _status);
            Map.OfflineEarnings.HandleAuth(uid ?? "", _status);
            Map.AdRewards.HandleAuth(uid ?? "", _status);
        }

        internal static void OnBackendStatus(ClientBackendStatus status)
        {
            _statusEvents++;
            _status = status;
            _settings = _settingsOverride != null
                ? _settingsOverride
                : ClientEnvironmentSettings.Load();
            if (!ClientReadAuthorization.AllowsLiveReads(_settings, status))
            {
                if (_liveAttached)
                    Detach();

                return;
            }

            if (_session == null)
            {
                _session = new ClientReadSession();
                _session.SetAsyncInvoker(_testAsyncInvoker ?? ClientFunctionsReadInvoker.Invoke);
            }

            if (_commands == null)
                _commands = new ClientCommandSession();
            if (_testCommandAsync != null)
                _commands.SetAsyncInvoker(_testCommandAsync);
            else if (!_commands.HasInvoker)
                _commands.SetAsyncInvoker(ClientFunctionsCommandInvoker.Invoke);

            _liveAttached = true;
            HookAuth();
        }

        static void Detach()
        {
            _liveAttached = false;
            UnhookAuth();
            _session = null;
            _commands = null;
            Map.MapJobsContractsRead.SignOut();
            Map.MapFleetStateRead.SignOut();
            Map.MapAcquisitionOffersRead.SignOut();
            Map.MapRoadDeliveriesRead.SignOut();
            Map.MapCompanyEconomyRead.SignOut();
            Map.MapFacilityWarehouseRead.SignOut();
            Map.MapCityStateRead.SignOut();
            Map.MapCompanySetup.SignOut();
            Map.MapJobsAccept.SignOut();
            Map.MapRoadEventsRead.SignOut();
            Map.MapDispatch.SignOut();
            Map.MapDeliveryClaim.SignOut();
            Map.MapRoadMoments.SignOut();
            Map.MapShopPurchase.SignOut();
            Map.MapPackShopRead.SignOut();
            Map.OfflineEarnings.SignOut();
            Map.AdRewards.SignOut();
        }

        /// <summary>
        /// Test seam for tests that check the "no session" screens: the backend looks Unconfigured/offline and
        /// every read is signed out, so the result is the same on a machine with a LocalClientEnvironment asset
        /// or an emulator sign-in as on a fresh one. Pair with <see cref="ReleaseNoSessionForTests"/>, which
        /// replays the real backend status (an approved emulator session attaches and reads again).
        /// </summary>
        internal static void HoldNoSessionForTests()
        {
            FirebaseClient.HoldOfflineForTests();
            Detach();
        }

        internal static void ReleaseNoSessionForTests()
        {
            // The real status is raised again; when this runtime listens (Play Mode) it attaches as at startup.
            FirebaseClient.ReleaseOfflineForTests();
        }

        static void HookAuth()
        {
            if (!FirebaseClient.SdkAppReady)
                return;

            FirebaseAuth auth;
            try
            {
                auth = FirebaseAuth.DefaultInstance;
            }
            catch (Exception)
            {
                auth = null;
            }

            if (auth == null)
                return;

            if (!_authHooked || _auth != auth)
            {
                if (_auth != null && _authHooked)
                    _auth.StateChanged -= OnAuthChanged;
                _auth = auth;
                _auth.StateChanged += OnAuthChanged;
                _authHooked = true;
                _authSubscriptions++;
#if UNITY_EDITOR
                ClientReadLifecycleTrace.AuthEvent(ClientReadLifecycleTrace.Event.AuthSubscribed);
#endif

            }

            PushUser(_auth.CurrentUser);
        }

        static void UnhookAuth()
        {
            if (_auth != null && _authHooked)
                _auth.StateChanged -= OnAuthChanged;
            _auth = null;
            _authHooked = false;
            SignedOut = false;
        }

        static void OnAuthChanged(object sender, EventArgs args)
        {
#if UNITY_EDITOR
            ClientReadLifecycleTrace.AuthEvent(ClientReadLifecycleTrace.Event.AuthStateChanged);
#endif

            var auth = sender as FirebaseAuth;
            var user = auth != null ? auth.CurrentUser : null;
#if UNITY_EDITOR
            ClientReadLifecycleTrace.ObserveUser(user != null);
#endif

            AuthSaid(user != null ? user.UserId : "");
        }

        /// <summary>Firebase's own word on who is signed in ("" for nobody); internal for tests.</summary>
        internal static void AuthSaid(string uid)
        {
            SignedOut = string.IsNullOrEmpty(uid);
            NotifyAuth(uid);
        }

        /// <summary>The first look at the user, when the runtime starts to listen: nobody may only mean not read yet.</summary>
        static void PushUser(FirebaseUser user)
        {
#if UNITY_EDITOR
            ClientReadLifecycleTrace.ObserveUser(user != null);
#endif

            if (user != null)
                SignedOut = false;
            NotifyAuth(user != null ? user.UserId : "");
        }
    }
}
