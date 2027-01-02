using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// Rides on every screen's bottom tab bar and opens the screen-wide moments lazily, without adding widgets
    /// until they are needed:
    /// - the first run on the world map, in the owner's order (<see cref="AppFirstRun"/>): the welcome, the company
    ///   name screen (<see cref="CompanyNamePanel"/>, only without a company; <see cref="MapCompanySetup"/> runs first
    ///   setup and is pumped here), the headquarters screen
    ///   (<see cref="MapHeadquartersPanel"/>, Ş9) while the backend's city state has none, then the first-run guide
    ///   (<see cref="AppTutorial"/>) the first time the world map is shown on this device;
    /// - a level-up popup (<see cref="RewardOverlay"/>) when a trusted getMyEconomyState read in this scene shows
    ///   the same company at a higher level than the previous read (the first read is only a baseline, so
    ///   opening a screen never celebrates an old level). Claims that already showed the level are not repeated;
    /// - the screen transition (<see cref="UiScreenCurtain"/>) when the screen shows after a tab switch (first
    ///   loaded, or the map switched on again);
    /// - the button press feel (<see cref="UiPressFeel"/>): every <see cref="PressSweepSeconds"/> it gives the
    ///   screen's buttons, including panels built later, the shared component (one hierarchy walk into a
    ///   reused list, no allocation once warm);
    /// - the screen's sound (<see cref="UiSoundPlayer"/>): the background music (a little lower on the map than
    ///   on the Facility) and, after a tab switch, the tab sound.
    /// Play mode only; a few integer compares per frame, no allocation.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AppMoments : MonoBehaviour
    {
        /// <summary>How often new buttons on the screen get the press feel.</summary>
        public const float PressSweepSeconds = 0.5f;

        AppTabBar _bar;
        bool _guideChecked;
        bool _sentToMap;
        float _held;
        float _welcomeHeld;
        float _setupHeld;
        CompanySetupStep _setupStep;
        float _waited;
        float _signInHeld;
        AppTutorial _tutorial;
        IAccountAuthenticator _welcomeAuth;
        readonly List<Button> _buttons = new List<Button>(64);
        float _sweep;
        FacilityEffectsSettings _effects;
        string _companyId;
        int _level;
        bool _started;
        int _mapReturns;
        FacilityShell _facility;

        public static AppMoments Attach(AppTabBar bar)
        {
            if (bar == null)
                return null;

            var moments = bar.GetComponent<AppMoments>();
            if (moments == null)
                moments = bar.gameObject.AddComponent<AppMoments>();
            moments._bar = bar;
            return moments;
        }

        RectTransform ScreenRoot => transform.parent as RectTransform;

        void Start()
        {
            if (!Application.isPlaying)
                return;
            _started = true;
            _mapReturns = AppNavigation.MapReturns;
            Arrive();
        }

        /// <summary>
        /// The map is not loaded again when the player comes back to it, it is switched on
        /// (<see cref="AppNavigation.MapReturns"/> counts those returns): the screen is greeted the same way.
        /// </summary>
        void OnEnable()
        {
            if (!_started || !Application.isPlaying || _mapReturns == AppNavigation.MapReturns)
                return;
            _mapReturns = AppNavigation.MapReturns;
            // As on a newly loaded screen, the next economy read is the baseline: a level reached (and celebrated)
            // on another screen is not celebrated again here.
            _companyId = null;
            DailyWaiting.MarkStale();
            Arrive();
        }

        /// <summary>A tab switch brought this screen up: fade in from the shell colour, start its sound.</summary>
        void Arrive()
        {
            UiScreenCurtain.Open(ScreenRoot, UiFeel.Read(ref _effects));
            SweepButtons();
            StartSound();
        }

        /// <summary>Starts the screen's music and, when a tab switch loaded this screen, plays the tab sound.</summary>
        void StartSound()
        {
            var sound = UiSoundPlayer.For(this);
            if (sound == null)
                return;
            sound.StartMusic(ScreenTab(gameObject.scene.name));
            // The tab bar played nothing on the old screen for a tab that loads this one (AppTabBar.Select).
            if (AppNavigation.LastTab != AppTab.None)
                sound.Play(AppTabBar.TabCue(AppNavigation.LastTab));
        }

        /// <summary>The tab whose music level a scene uses: the Facility, the map, else the Company screen.</summary>
        internal static AppTab ScreenTab(string sceneName)
        {
            if (sceneName == AppNavigation.FacilitySceneName)
                return AppTab.Facility;
            if (sceneName == AppNavigation.MapSceneName)
                return AppTab.WorldMap;
            return AppTab.Company;
        }

        /// <summary>Gives the screen's buttons the press feel; returns how many were new (tests call it).</summary>
        internal int SweepButtons()
        {
            _sweep = 0f;
            return UiPressFeel.AttachAll(ScreenRoot, _buttons);
        }

        void LateUpdate()
        {
            if (!Application.isPlaying)
                return;

            _sweep += Time.unscaledDeltaTime;
            if (_sweep >= PressSweepSeconds)
                SweepButtons();
            PumpReads();
            CheckFirstRun();
            CheckNotifications();
            CheckEarnings();
            CheckPurchases();
            CheckAccountNudge();
            MobileFrameRate.Follow(Time.unscaledTime);
            WatchLevel(MapCompanyStore.HasTrusted, MapCompanyStore.HasTrusted ? MapCompanyStore.Economy.CompanyId : null, MapCompanyStore.HasTrusted ? MapCompanyStore.Economy.Level : 0);
            CheckTeamGift();
            DailyWaiting.Tick();
            CheckRewardGuide();
        }

        /// <summary>
        /// "Collect your reward" (<see cref="RewardGuide"/>), on the map and the Company screen, after everything else that
        /// wants the screen. Never in the demo: nothing waits there for good.
        /// </summary>
        void CheckRewardGuide()
        {
            if (_bar == null || (_bar.Active != AppTab.WorldMap && _bar.Active != AppTab.Company))
                return;
            var onMap = _bar.Active == AppTab.WorldMap;
            if (!onMap && _company == null)
                _company = GetComponentInParent<CompanyShell>();
            MapPanelCover own = null;
            if (onMap)
                own = MapArrivalStrip.CurrentCover;
            else if (_company != null && _company.Daily != null)
                own = _company.Daily.Cover;
            var clear = MapCompanyStore.HasTrusted && !MapDispatchDemo.Active
                && !(onMap && (!_guideChecked || MapGestures.FirstRunHoldsTaps))
                && !MapHeadquartersPanel.AnyOpen && !AccountSignInPanel.AnyOpen && !CompanyNamePanel.AnyOpen
                && !(AppTutorial.AnyOpen && !RewardGuide.AnyOpen) && !(_tutorial != null && _tutorial.IsOpen)
                && !NotificationPromptDialog.AnyOpen && !OfflineEarnings.CardDue && !OfflineEarningsCard.AnyOpen && !MapPackPurchase.HasGrant
                && !(onMap && !TeamGift.IsPutOff && (TeamGift.Waits || TeamGift.TryReceipt(out _)))
                && !CompanyRenameDialog.AnyOpen && !(_company != null && _company.Badges != null && _company.Badges.IsOpen)
                && !MapPanelCover.AnyOpen(gameObject.scene, own);
            RewardGuide.Tick(ScreenRoot, _bar, _company, clear, Time.unscaledDeltaTime);
        }

        CompanyShell _company;

        /// <summary>
        /// The reads that go again by themselves after a failure, on every tab: the connection card promises it, and with
        /// another tab picked under the card nothing asked any more (played on the local server, 27 Dec). The city read's
        /// slow retry is pumped here too (Ş8: nothing else asks for it before the city screens).
        /// </summary>
        static void PumpReads()
        {
            MapCityStateRead.TryRefresh();
            MapCompanySetup.TryRefresh();
            MapReadRecovery.Tick();
            AdRewards.Tick();
        }

        /// <summary>
        /// One look at the first run (<see cref="AppFirstRun"/>), every frame on the world map: integer and bool reads,
        /// no allocation once the screens exist.
        /// </summary>
        void CheckFirstRun()
        {
            if (_bar == null || _bar.Active != AppTab.WorldMap)
            {
                MapGestures.FirstRunHoldsTaps = false;
                FirstRunCurtain.Lift();
                ShowWait(false);
                // The account was deleted or signed out on another tab: the welcome is on the map.
                if (_bar != null && !_sentToMap && ClientJobsRuntime.SignedOut && !AccountDeletePanel.AnyOpen && WelcomeDue())
                {
                    _sentToMap = true;
                    AppSettingsPanel.Close(ScreenRoot);
                    _bar.Select(AppTab.WorldMap);
                }

                return;
            }

            _sentToMap = false;
            var city = MapCityStore.Current;
            // The guide may also be opened from Settings: look for it with the button sweep (twice a second), not every frame.
            if (_tutorial == null && _sweep == 0f && ScreenRoot != null)
                _tutorial = ScreenRoot.GetComponentInChildren<AppTutorial>(true);
            // AnyOpen, not only this screen's own reference: no screen opens the welcome over an open guide.
            var overlayOpen = MapHeadquartersPanel.AnyOpen || AccountSignInPanel.AnyOpen || CompanyNamePanel.AnyOpen
                || FounderWelcomeCard.AnyOpen || ConnectionCard.AnyOpen || AccountDeletePanel.AnyOpen || AppTutorial.AnyOpen || (_tutorial != null && _tutorial.IsOpen);
            var guideDue = !_guideChecked && AppTutorial.AutoOpenEnabled && !AppTutorial.HasSeen();
            var welcomeDue = !overlayOpen && WelcomeDue();
            if (MapCompanySetup.Step != CompanySetupStep.Idle)
                AccountWelcome.SessionReached();
            if (_setupStep != MapCompanySetup.Step)
            {
                _setupStep = MapCompanySetup.Step;
                _setupHeld = 0f;
            }

            var step = AppFirstRun.Next(new AppFirstRunFacts
            {
                OnMap = true,
                OverlayOpen = overlayOpen,
                WelcomeDue = welcomeDue,
                WelcomePending = !overlayOpen && !welcomeDue && WelcomePending(),
                WelcomeHeldSeconds = _welcomeHeld,
                CompanyDue = MapCompanySetup.NeedsPlayer,
                SetupPending = SetupPending(MapCompanySetup.Step, MapCompanySetup.NeedsPlayer),
                OutOfReach = MapCompanySetup.OutOfReach,
                SetupHeldSeconds = _setupHeld,
                SignInPending = SignInPending(AccountWelcome.AwaitingSession, MapCompanySetup.Step),
                SignInHeldSeconds = _signInHeld,
                FounderDue = FounderWelcome.Due,
                FounderPending = MapCompanySetup.FounderPending,
                SetupDone = MapCompanySetup.Done,
                HeadquartersDue = HeadquartersDue(city),
                HeadquartersLoading = city.Status == MapCityStateStatus.Loading,
                GuideDue = guideDue,
                HeldSeconds = _held
            });
            MapGestures.FirstRunHoldsTaps = AppFirstRun.HoldsMapTaps(step, MapHeadquartersPanel.Choosing, MapHeadquartersPanel.AnyOpen);
            FirstRunCurtain.Follow(step, MapHeadquartersPanel.AnyOpen || AccountSignInPanel.WelcomeOpen || CompanyNamePanel.AnyOpen
                || (FirstRunCurtain.Up && (FounderWelcomeCard.AnyOpen || ConnectionCard.AnyOpen)), Time.unscaledDeltaTime);
            if (AppFirstRun.OpensCard(step))
                ClearCitySelection();
            ShowWait(AppFirstRun.ShowsWait(step));
            switch (step)
            {
                case FirstRunStep.WaitWelcome:
                    _welcomeHeld += Time.unscaledDeltaTime;
                    break;
                case FirstRunStep.Company:
                    if (IsNewPlayer(MapCompanySetup.Step))
                    {
                        AppTutorial.ResetSeen();
                        AccountNudge.Forget();
                        _guideChecked = false;
                        _nudgeDone = false;
                    }

                    CompanyNamePanel.Open(ScreenRoot);
                    break;
                case FirstRunStep.WaitSetup:
                    _setupHeld += Time.unscaledDeltaTime;
                    break;
                case FirstRunStep.Connection:
                    ConnectionCard.Open(ScreenRoot);
                    break;
                case FirstRunStep.WaitSignIn:
                    _signInHeld += Time.unscaledDeltaTime;
                    break;
                case FirstRunStep.Welcome:
                    // After a deleted account or a sign-out in this session: the waits start over with the next player.
                    AppSettingsPanel.Close(ScreenRoot);
                    _held = 0f;
                    _setupHeld = 0f;
                    _signInHeld = 0f;
                    if (AccountSignInPanel.OpenWelcome(ScreenRoot) == null)
                        AccountWelcome.MarkSeen();
                    break;
                case FirstRunStep.Founder:
                    FounderWelcomeCard.Open(ScreenRoot);
                    break;
                case FirstRunStep.Headquarters:
                    MapHeadquartersPanel.Open(ScreenRoot);
                    break;
                case FirstRunStep.Wait:
                    _held += Time.unscaledDeltaTime;
                    break;
                case FirstRunStep.Guide:
                    _guideChecked = true;
                    // The first job is learnt by doing it; without a job to do the tour of the tabs opens instead.
                    if (MapFirstJobGuide.Open(ScreenRoot, _bar) != null)
                        break;
                    _tutorial = AppTutorial.Attach(ScreenRoot);
                    if (_tutorial != null && !_tutorial.IsOpen)
                        _tutorial.Open();
                    break;
                default:
                    if (!guideDue)
                        _guideChecked = true;
                    break;
            }
        }

        /// <summary>
        /// The wait card, once a wait is longer than <see cref="SetupWaitCard.ShowAfterSeconds"/>. It is not one of the
        /// open cards the first run stops for: the steps go on under it, and it closes in the frame the wait ends.
        /// </summary>
        void ShowWait(bool waiting)
        {
            if (!waiting)
            {
                _waited = 0f;
                SetupWaitCard.Close();
                return;
            }

            _waited += Time.unscaledDeltaTime;
            if (_waited < SetupWaitCard.ShowAfterSeconds || SetupWaitCard.AnyOpen)
                return;
            ClearCitySelection();
            SetupWaitCard.Open(ScreenRoot);
        }

        void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                // A long ad is no time away: no earnings card after it.
                if (!AdRewards.Watching)
                    OfflineEarnings.Paused();
                MapArrivalNotices.Leave();
                AppAnalytics.Events.Background(_bar != null ? _bar.Active : AppTab.None, MapDispatch.TrucksOnRoad);
            }
            else
            {
                OfflineEarnings.Resumed();
                MapArrivalNotices.Return();
                AppNotifications.Returned();
                MapPackPurchase.Returned();
                MapReadRecovery.Now();
                AppAnalytics.Events.Foreground();
            }
        }

        /// <summary>
        /// Every frame, cheap: the store's read asks again while nothing is loaded, a delivery is shown (at once to the
        /// player who just bought it; one the store brought up by itself waits until nothing else is open), and the map
        /// turns to the cities "See on the map" asked for.
        /// </summary>
        void CheckPurchases()
        {
            MapPackShopRead.TryRefresh();
            var onMap = _bar != null && _bar.Active == AppTab.WorldMap;
            if (onMap && MapPackCheckout.TakeCities(out var cities))
                MapPackCheckout.Focus(MapCommandShell.Find(gameObject.scene), cities);
            if (!MapPackPurchase.HasGrant)
                return;
            var calm = !(onMap && (!_guideChecked || MapGestures.FirstRunHoldsTaps))
                && !MapHeadquartersPanel.AnyOpen && !AccountSignInPanel.AnyOpen && !CompanyNamePanel.AnyOpen && !AppTutorial.AnyOpen
                && !NotificationPromptDialog.AnyOpen && !OfflineEarningsCard.AnyOpen && !MapPanelCover.AnyOpen(gameObject.scene, null);
            MapPackCheckout.ShowDelivered(ScreenRoot, calm);
        }

        /// <summary>
        /// The card of a return to the game, once, on the map or the Facility, when nothing else has the screen: the first
        /// run, the guide, an open panel or result, and the road decision and arrival strips all go first
        /// (<see cref="MapPanelCover"/> marks them).
        /// </summary>
        void CheckEarnings()
        {
            var onMap = _bar != null && _bar.Active == AppTab.WorldMap;
            if (onMap && MapDispatchDemo.Active)
                OfflineEarnings.BeginDemo(true);
            if (!OfflineEarnings.CardDue || _bar == null || (!onMap && _bar.Active != AppTab.Facility))
                return;
            if (onMap && (!_guideChecked || MapGestures.FirstRunHoldsTaps))
                return;
            if (MapHeadquartersPanel.AnyOpen || AccountSignInPanel.AnyOpen || CompanyNamePanel.AnyOpen || AppTutorial.AnyOpen
                || NotificationPromptDialog.AnyOpen || MapPanelCover.AnyOpen(gameObject.scene, null))
                return;
            if (!onMap)
            {
                if (_facility == null)
                    _facility = GetComponentInParent<FacilityShell>();
                if (_facility != null && ((_facility.StaffPanel != null && _facility.StaffPanel.IsOpen)
                        || (_facility.BuildPanel != null && _facility.BuildPanel.CoversHud)))
                    return;
            }

            OfflineEarningsCard.Open(ScreenRoot);
        }

        /// <summary>
        /// B3/B4 every frame: the topics follow the switch and the language (cheap when nothing changed), a tap on a
        /// notification opens the world map, and the one-time explainer comes after the first collected delivery,
        /// on the map, when nothing else is open.
        /// </summary>
        void CheckNotifications()
        {
            MapArrivalNotices.Begin();
            AppNotifications.Tick(LocaleService.CurrentCode);
            if (AppNotifications.TakeOpened() && _bar != null && _bar.Active != AppTab.WorldMap)
                _bar.Select(AppTab.WorldMap);
            if (_bar == null || _bar.Active != AppTab.WorldMap || NotificationPromptDialog.AnyOpen || OfflineEarningsCard.AnyOpen)
                return;
            if (!NotificationPrompt.Due(AppNotifications.Available, AppNotifications.Asked, MapContractResultView.CollectedThisSession > 0))
                return;
            if (MapHeadquartersPanel.AnyOpen || AccountSignInPanel.AnyOpen || CompanyNamePanel.AnyOpen || FounderWelcomeCard.AnyOpen || AppTutorial.AnyOpen
                || (_tutorial != null && _tutorial.IsOpen))
                return;
            NotificationPromptDialog.Open(ScreenRoot);
        }

        /// <summary>
        /// The second truck, a gift (<see cref="TeamGift"/>): on the map or the Facility, once the level-up and everything else
        /// that was open has closed and a breath has passed. Without an answer the card stays until the truck is there.
        /// </summary>
        void CheckTeamGift()
        {
            if (_bar == null || TeamGiftCard.AnyOpen || TeamGift.IsPutOff || !(TeamGift.Waits || TeamGift.TryReceipt(out _)))
                return;
            var onMap = _bar.Active == AppTab.WorldMap;
            if (!onMap && _bar.Active != AppTab.Facility)
                return;
            if (!onMap && _facility == null)
                _facility = GetComponentInParent<FacilityShell>();
            if ((onMap && (!_guideChecked || MapGestures.FirstRunHoldsTaps))
                || MapHeadquartersPanel.AnyOpen || AccountSignInPanel.AnyOpen || CompanyNamePanel.AnyOpen || AppTutorial.AnyOpen
                || (_tutorial != null && _tutorial.IsOpen) || NotificationPromptDialog.AnyOpen || OfflineEarnings.CardDue
                || OfflineEarningsCard.AnyOpen || MapPackPurchase.HasGrant || MapPanelCover.AnyOpen(gameObject.scene, null)
                || (!onMap && _facility != null && ((_facility.StaffPanel != null && _facility.StaffPanel.IsOpen)
                    || (_facility.BuildPanel != null && _facility.BuildPanel.CoversHud))))
            {
                _giftCalm = 0f;
                return;
            }

            _giftCalm += Time.unscaledDeltaTime;
            if (_giftCalm < GiftCalmSeconds)
                return;
            _giftCalm = 0f;
            TeamGiftCard.Open(ScreenRoot);
        }

        const float GiftCalmSeconds = 1f;
        float _giftCalm;

        /// <summary>
        /// A guest's one reminder to link an account (<see cref="AccountNudge"/>): on the map, when nothing else is open and
        /// has not been for a moment. The account itself is asked only once the company is worth keeping.
        /// </summary>
        void CheckAccountNudge()
        {
            if (_nudgeDone || _bar == null || _bar.Active != AppTab.WorldMap || !_guideChecked || !AccountFeatures.SignIn)
                return;
            var level = MapCompanyStore.HasTrusted ? MapCompanyStore.Economy.Level : 0;
            if (level < AccountNudge.Level && AccountNudge.OwnTrucks() < AccountNudge.Trucks)
                return;
            if (MapGestures.FirstRunHoldsTaps || AccountSignInPanel.AnyOpen || AppTutorial.AnyOpen || (_tutorial != null && _tutorial.IsOpen)
                || OfflineEarnings.CardDue || MapPackPurchase.HasGrant || TeamGift.Waits || MapPanelCover.AnyOpen(gameObject.scene, null))
            {
                _nudgeCalm = 0f;
                return;
            }

            _nudgeCalm += Time.unscaledDeltaTime;
            if (_nudgeCalm < NudgeCalmSeconds)
                return;
            _nudgeDone = true;
            _welcomeAuth ??= new FirebaseAccountAuthenticator();
            if (!AccountNudge.Due(true, AccountNudge.Shown, AccountNudge.OwnTrucks(), level,
                    _welcomeAuth.IsSignedIn && _welcomeAuth.Link == AccountLink.None, AccountNudge.CanLink(_welcomeAuth)))
                return;
            AccountNudge.MarkShown();
            AccountSignInPanel.OpenReminder(ScreenRoot);
        }

        /// <summary>
        /// Pure: the player founds a company now, also on a device that had one before (a deleted account), so the guide and the
        /// reminder start over. The name screen that only says "Try again" for a company that exists is no new player.
        /// </summary>
        internal static bool IsNewPlayer(CompanySetupStep step) => step == CompanySetupStep.NeedName;

        const float NudgeCalmSeconds = 3f;
        float _nudgeCalm;
        bool _nudgeDone;

        /// <summary>
        /// G1: the welcome once, before the headquarters screen, and again when nobody is signed in any more. The authenticator
        /// (Firebase's user and its providers) is asked only while it is owed and a provider can give a token on this device.
        /// </summary>
        bool WelcomeDue()
        {
            if (!AccountFeatures.SignIn || !AccountWelcome.Owed)
                return false;
            if (!AnyWayIn)
                return false;
            _welcomeAuth ??= new FirebaseAccountAuthenticator();
            var ready = _welcomeAuth.IsAvailable(AccountProvider.Apple) || _welcomeAuth.IsAvailable(AccountProvider.Google)
                || (GuestPlaysHere && FirebaseClient.SdkAppReady);
            if (!ready)
                return false;
            return AccountWelcome.Due(true, false, true, _welcomeAuth.Link != AccountLink.None);
        }

        /// <summary>
        /// A provider can give a token here, or this is a phone, where a guest can always play: one without Google's
        /// services (and no Apple) saw no welcome and so never got a session (27 Dec).
        /// </summary>
        static bool AnyWayIn => GuestPlaysHere
            || AccountProviders.IsAvailable(AccountProvider.Apple) || AccountProviders.IsAvailable(AccountProvider.Google);

        static bool GuestPlaysHere =>
            GuestPlays(Application.isMobilePlatform, Application.isEditor, FirebaseClient.Current.Decision);

        /// <summary>
        /// Pure: a guest can play on every phone, and in the editor connected to the live server (31 Dec: the owner's
        /// first live try in the editor saw no welcome and stayed in the demo). The editor on the emulator keeps its
        /// own test sign-in.
        /// </summary>
        internal static bool GuestPlays(bool phone, bool editor, ClientConnectionDecision decision)
        {
            return phone || (editor && decision == ClientConnectionDecision.ConnectToProduction);
        }

        /// <summary>
        /// The welcome may still become due: Firebase has not finished starting, so <see cref="WelcomeDue"/> cannot
        /// say yet (device bug, 22 Dec: the guide opened first and the welcome came over it).
        /// </summary>
        static bool WelcomePending()
        {
            var status = FirebaseClient.Current;
            return AppFirstRun.WelcomePending(
                AccountFeatures.SignIn,
                AccountWelcome.Seen,
                AnyWayIn,
                FirebaseClient.SdkAppReady,
                status.Phase);
        }

        MapMarkerLayer _markers;

        /// <summary>
        /// A first-run card opens: no selected city (its ring and its city panel) stays behind it (iOS run, 22 Dec:
        /// Hatay, tapped before the name screen, stayed selected behind the name, headquarters and guide cards).
        /// </summary>
        void ClearCitySelection()
        {
            if (_markers == null)
                _markers = FindAnyObjectByType<MapMarkerLayer>();
            if (_markers != null)
                _markers.ClearSelection();
        }

        /// <summary>First setup is under way without the player (not signed in, done or waiting for the name: not pending).</summary>
        /// <summary>
        /// Pure: the welcome closed on a sign-in whose session first setup has not seen yet (its step is still Idle:
        /// no identity or company read has started), so whether there is a company is not known.
        /// </summary>
        internal static bool SignInPending(bool awaitingSession, CompanySetupStep step)
        {
            return awaitingSession && step == CompanySetupStep.Idle;
        }

        internal static bool SetupPending(CompanySetupStep step, bool needsPlayer)
        {
            return !needsPlayer && step != CompanySetupStep.Idle && step != CompanySetupStep.Done;
        }

        /// <summary>
        /// The headquarters screen is due when the backend's own city state (never a fixture or the demo) says the
        /// player has none (Ş9; players from before v2.0 too).
        /// </summary>
        internal static bool HeadquartersDue(MapCitySnapshot city)
        {
            return city.Ready && !city.Synthetic && !city.HasHeadquarters;
        }

        /// <summary>
        /// Another popup on this screen (the Facility claim) already celebrated <paramref name="level"/>: the next
        /// economy read reaching it is not celebrated again. Before a baseline exists the read is a baseline anyway.
        /// </summary>
        internal void NoteLevelShown(int level)
        {
            if (_companyId != null && level > _level)
                _level = level;
        }

        /// <summary>
        /// One economy observation; true when it opened a level-up. The first trusted read of a company is the
        /// baseline. Tests call it directly.
        /// </summary>
        internal bool WatchLevel(bool trusted, string companyId, int level)
        {
            if (!trusted || string.IsNullOrEmpty(companyId) || level <= 0)
            {
                if (!trusted)
                    _companyId = null;
                return false;
            }

            if (_companyId != companyId)
            {
                _companyId = companyId;
                _level = level;
                return false;
            }

            if (level <= _level)
                return false;

            var before = _level;
            _level = level;
            if (!RewardMoments.LeveledUp(before, level))
                return false;
            // The level that brings the second truck: its card says both (2 Jan 2027), on the map or the Facility.
            if (TeamGift.TakeLevelUp(before, level))
                return false;

            var overlay = RewardOverlay.Attach(ScreenRoot);
            return overlay != null && overlay.Show(RewardMoment.LevelUp(level, null));
        }
    }
}
