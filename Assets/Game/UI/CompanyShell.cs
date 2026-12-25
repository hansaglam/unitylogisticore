using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// Landscape company overview, the Company tab. Widgets are created at play and are not written into the scene.
    /// The shared top bar carries the brand; there is no Home screen to return to (the tab bar navigates).
    ///
    /// One design pattern (owner, 21 Dec, item 2): the screen is one card like the Fleet screen's
    /// (<see cref="UiGlass.Panel(Transform,string,float,out Image)"/> with an opaque fill, so nothing behind shows
    /// through), laid out by <see cref="CompanyShellLayout"/>. Its title row reads "Company"; on the left the
    /// company's identity: a picture well, the name, the level with its XP bar, the headquarters and the founding
    /// date; under it small stat tiles for the data the client really has (Company Score, this week, trucks,
    /// drivers). On the right Daily rewards with the countdown to the next day (it opens the
    /// <see cref="DailyPanel"/>) and the locked "Marketplace · Coming soon" (a short note says vehicle trading
    /// arrives in March; nothing opens or is sent). The season notice (v2.0: the weekly leaderboard returns in
    /// January) is a thin strip above the card; its close button hides it for the session. Without data a value
    /// reads "—" in its place; the old "Not connected yet" box is gone. A failed read shows "Try again" in the title
    /// row.
    ///
    /// Every value is read, never derived: name, score and level/XP from getMyCompanyState and getMyEconomyState
    /// (<see cref="CompanyScoreSource"/>, the signed-in session; the trusted map read in
    /// <see cref="MapCompanyStore"/> as a fallback for level and XP), trucks and drivers from
    /// <see cref="MapFleetStore"/>, the headquarters from the owned facility in <see cref="MapWarehouseStore"/>. The
    /// XP bar fills from getMyEconomyState's level band (<see cref="ClientEconomyState.LevelProgress"/>: the share of
    /// the way from this level's floor to the next threshold, full at the last level; empty when the backend sent no
    /// band). "Founded" is getMyCompanyState's <c>foundedAt</c> as a date in Türkiye time
    /// (<see cref="LocalizedFormatting.GameDate"/>), never raw ISO; "—" when none was read.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CompanyShell : MonoBehaviour
    {
        public const string CardName = "Overview";
        public const string StripName = "LeaderboardNotice";
        public const string RetryName = "CompanyRetry";

        /// <summary>The stat tiles, left to right.</summary>
        public const int TileScore = 0;
        public const int TileWeekly = 1;
        public const int TileTrucks = 2;
        public const int TileDrivers = 3;

        static readonly string[] TileNames = { "ScoreTile", "WeeklyTile", "TrucksTile", "DriversTile" };

        /// <summary>The XP bar's height and corner, design points (the top bar's bar is 3 pt; this card has room for 6).</summary>
        const float XpBarHeight = 6f;
        const float XpBarRadius = 3f;

        /// <summary>
        /// What the card was last written from: plain values and references, so the per-frame check allocates
        /// nothing (a snapshot's array is new whenever the store changes).
        /// </summary>
        readonly struct PresentKey
        {
            readonly string _locale;
            readonly bool _hasScore;
            readonly int _total;
            readonly int _weekly;
            readonly string _name;
            readonly bool _hasEconomy;
            readonly int _level;
            readonly int _xp;
            readonly int _floor;
            readonly int _next;
            readonly bool _atMax;
            readonly long _foundedTicks;
            readonly MapFleetStatus _fleetStatus;
            readonly object _fleet;
            readonly string _hq;
            readonly bool _failed;
            readonly int _demo;
            readonly bool _founder;
            readonly string _packBadge;

            public PresentKey(string locale, bool hasScore, ClientCompanyScore score, string name, bool hasEconomy, ClientEconomyState economy, long foundedTicks, MapFleetSnapshot fleet, string hq, bool failed, int demo, bool founder, string packBadge)
            {
                _packBadge = packBadge;
                _founder = founder;
                _demo = demo;
                _locale = locale;
                _hasScore = hasScore;
                _total = hasScore ? score.Total : 0;
                _weekly = hasScore ? score.Weekly : 0;
                _name = name;
                _hasEconomy = hasEconomy;
                _level = hasEconomy ? economy.Level : 0;
                _xp = hasEconomy ? economy.Xp : 0;
                _floor = hasEconomy ? economy.LevelFloorXp : 0;
                _next = hasEconomy ? economy.NextLevelXp : 0;
                _atMax = hasEconomy && economy.AtMaxLevel;
                _foundedTicks = foundedTicks;
                _fleetStatus = fleet.Status;
                _fleet = fleet.Assets;
                _hq = hq;
                _failed = failed;
            }

            public bool Same(PresentKey other)
            {
                return _locale == other._locale && _hasScore == other._hasScore && _total == other._total && _weekly == other._weekly
                    && _name == other._name && _hasEconomy == other._hasEconomy && _level == other._level && _xp == other._xp
                    && _floor == other._floor && _next == other._next && _atMax == other._atMax && _foundedTicks == other._foundedTicks
                    && _fleetStatus == other._fleetStatus && ReferenceEquals(_fleet, other._fleet) && _hq == other._hq && _failed == other._failed && _demo == other._demo && _founder == other._founder && _packBadge == other._packBadge;
            }
        }

        Image _background;
        ShellTopBar _topBar;
        AppTabBar _tabBar;
        bool _built;
        bool _subscribed;
        bool _marketListening;
        bool _dailyListening;
        bool _announcementListening;
        bool _retryListening;
        int _width = -1;
        int _height = -1;
        Rect _safe;
        bool _layoutApplied;
        float _unit = -1f;
        readonly List<KeyValuePair<Image, float>> _rounded = new List<KeyValuePair<Image, float>>(24);

        RectTransform _safeRoot;
        RectTransform _card;
        Image _cardFill;
        Text _title;
        RectTransform _announcement;
        Image _announcementIcon;
        Text _announcementBody;
        Button _announcementClose;
        LocalizedString _announcementSource;

        RectTransform _well;
        Image _wellIcon;
        Text _name;
        RectTransform _founderPlate;
        Image _founderIcon;
        Text _founder;
        RectTransform _packPlate;
        Image _packIcon;
        Text _pack;
        RectTransform _demoPlate;
        Text _demo;
        Text _level;
        Text _xp;
        RectTransform _xpTrack;
        RectTransform _xpFill;
        Text _hqLabel;
        Text _hqValue;
        Image _hqIcon;
        Image _foundedIcon;
        Text _foundedLabel;
        Text _foundedValue;

        readonly RectTransform[] _tiles = new RectTransform[CompanyShellLayout.TileCount];
        readonly Text[] _tileLabels = new Text[CompanyShellLayout.TileCount];
        readonly Text[] _tileValues = new Text[CompanyShellLayout.TileCount];
        readonly Image[] _tileIcons = new Image[CompanyShellLayout.TileCount];
        static readonly string[] TileIcons = { UiIcons.Score, UiIcons.Market, UiIcons.Truck, UiIcons.Driver };

        Button _dailyButton;
        Image _dailyIcon;
        Text _dailyLabel;
        Text _dailyCountdown;
        long _countdownSecond = long.MinValue;
        DailyPanel _daily;

        Button _marketButton;
        Image _marketIcon;
        Text _marketLabel;
        string _soonText = string.Empty;

        Image _errorIcon;
        Text _errorText;
        Button _retry;

        RectTransform _note;
        Text _noteText;
        CanvasGroup _noteGroup;
        float _noteLeft;

        CompanyScoreSource _scoreSource;
        PresentKey _presented;
        bool _hasPresented;
        string _hq = string.Empty;
        int _hqVersion = int.MinValue;
        float _sessionClock;

        /// <summary>How often a demo Company screen looks for a signed-in session, in seconds.</summary>
        public const float SessionCheckSeconds = 2f;

        /// <summary>
        /// True once the player closed the leaderboard notice; it stays closed until the app restarts.
        /// </summary>
        internal static bool LeaderboardNoticeDismissed { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession()
        {
            LeaderboardNoticeDismissed = false;
        }

        public Button MarketButton => _marketButton;

        /// <summary>How long the Marketplace note stays up after a tap, in seconds (the last part fades).</summary>
        public const float NoteSeconds = 3f;
        const float NoteFadeSeconds = 0.4f;

        /// <summary>True while the Marketplace "arrives in March" note is shown.</summary>
        public bool MarketNoteVisible => _note != null && _note.gameObject.activeSelf;
        public string MarketNoteText => MarketNoteVisible && _noteText != null ? _noteText.text : string.Empty;

        /// <summary>The "Coming soon" part of the locked Marketplace's label ("Marketplace · Coming soon").</summary>
        public string MarketBadgeText => _marketLabel != null && _marketLabel.gameObject.activeInHierarchy ? _soonText : string.Empty;
        public string MarketText => _marketLabel != null ? _marketLabel.text : string.Empty;
        internal RectTransform MarketNoteRect => _note;
        internal Text MarketLabel => _marketLabel;
        public ShellTopBar TopBar => _topBar;

        /// <summary>True while the weekly leaderboard notice is shown.</summary>
        public bool AnnouncementVisible => _announcement != null && _announcement.gameObject.activeSelf;
        public string AnnouncementText => AnnouncementVisible && _announcementBody != null ? _announcementBody.text : string.Empty;
        public Button AnnouncementCloseButton => _announcementClose;
        internal RectTransform AnnouncementRect => _announcement;
        internal Text AnnouncementLabel => _announcementBody;
        public AppTabBar TabBar => _tabBar;

        public Button DailyButton => _dailyButton;
        public string DailyButtonText => _dailyLabel != null ? _dailyLabel.text : string.Empty;
        public string DailyCountdownText => _dailyCountdown != null ? _dailyCountdown.text : string.Empty;
        public DailyPanel Daily => _daily;
        public CompanyScoreSource ScoreSource => _scoreSource;
        public bool ScoreVisible => _tiles[TileScore] != null && _tiles[TileScore].gameObject.activeInHierarchy;
        public string ScoreTotalLabel => TileLabel(TileScore);
        public string ScoreTotalText => TileValue(TileScore);
        public string ScoreWeeklyLabel => TileLabel(TileWeekly);
        public string ScoreWeeklyText => TileValue(TileWeekly);
        internal RectTransform ScoreRect => _tiles[TileScore];
        internal RectTransform DailyRect => _dailyButton != null ? (RectTransform)_dailyButton.transform : null;

        public string TileLabel(int index) => index >= 0 && index < _tileLabels.Length && _tileLabels[index] != null ? _tileLabels[index].text : string.Empty;
        public string TileValue(int index) => index >= 0 && index < _tileValues.Length && _tileValues[index] != null ? _tileValues[index].text : string.Empty;
        internal RectTransform TileRect(int index) => index >= 0 && index < _tiles.Length ? _tiles[index] : null;

        /// <summary>The identity block's texts.</summary>
        public string CompanyNameText => _name != null ? _name.text : string.Empty;
        public bool FounderVisible => _founderPlate != null && _founderPlate.gameObject.activeSelf;
        public string FounderText => _founder != null ? _founder.text : string.Empty;
        internal RectTransform FounderPlate => _founderPlate;
        public bool PackBadgeVisible => _packPlate != null && _packPlate.gameObject.activeSelf;
        public string PackBadgeText => _pack != null ? _pack.text : string.Empty;
        internal RectTransform PackPlate => _packPlate;
        internal Text NameLabel => _name;
        public string LevelText => _level != null ? _level.text : string.Empty;
        public string XpText => _xp != null ? _xp.text : string.Empty;
        public string HeadquartersText => _hqValue != null ? _hqValue.text : string.Empty;
        public string FoundedText => _foundedValue != null ? _foundedValue.text : string.Empty;
        public string TitleText => _title != null ? _title.text : string.Empty;
        public bool XpBarVisible => _xpTrack != null && _xpTrack.gameObject.activeInHierarchy;
        public float XpFill => _xpFill != null ? _xpFill.anchorMax.x : 0f;

        /// <summary>True while the title row offers "Try again" (the last live read failed).</summary>
        public bool RetryVisible => _retry != null && _retry.gameObject.activeSelf;
        public Button RetryButton => _retry;
        public string ErrorText => _errorText != null && _errorText.gameObject.activeSelf ? _errorText.text : string.Empty;

        internal RectTransform CardRect => _card;
        internal Image CardFill => _cardFill;
        internal Text Title => _title;

        /// <summary>Every text on the card and the strip (layout tests check none is clipped).</summary>
        internal Text[] CardTexts()
        {
            var list = new List<Text>(32);
            if (_card != null)
                list.AddRange(_card.GetComponentsInChildren<Text>(false));
            if (_announcement != null && _announcement.gameObject.activeSelf)
                list.AddRange(_announcement.GetComponentsInChildren<Text>(false));
            return list.ToArray();
        }

        void Awake()
        {
            BuildIfNeeded();
        }

        void OnEnable()
        {
            if (!Application.isPlaying)
                return;

            ScreenLayouts.Apply(ScreenLayoutMode.Landscape);
            Subscribe();
            if (_marketButton != null && !_marketListening)
            {
                _marketButton.onClick.AddListener(ShowMarketNote);
                _marketListening = true;
            }

            if (_announcementClose != null && !_announcementListening)
            {
                _announcementClose.onClick.AddListener(DismissAnnouncement);
                _announcementListening = true;
            }

            if (_dailyButton != null && !_dailyListening)
            {
                _dailyButton.onClick.AddListener(OpenDaily);
                _dailyListening = true;
            }

            if (_retry != null && !_retryListening)
            {
                _retry.onClick.AddListener(Retry);
                _retryListening = true;
            }

            ChooseScoreSource();
            EnsureDailySource();
            ApplyCurrentScreen();
        }

        void OnDisable()
        {
            if (_marketButton != null && _marketListening)
            {
                _marketButton.onClick.RemoveListener(ShowMarketNote);
                _marketListening = false;
            }

            if (_announcementClose != null && _announcementListening)
            {
                _announcementClose.onClick.RemoveListener(DismissAnnouncement);
                _announcementListening = false;
            }

            if (_dailyButton != null && _dailyListening)
            {
                _dailyButton.onClick.RemoveListener(OpenDaily);
                _dailyListening = false;
            }

            if (_retry != null && _retryListening)
            {
                _retry.onClick.RemoveListener(Retry);
                _retryListening = false;
            }

            Unsubscribe();
        }

        void OnDestroy()
        {
            Unsubscribe();
            if (_topBar != null)
                _topBar.Dispose();
            if (_announcementSource != null)
            {
                ((System.IDisposable)_announcementSource).Dispose();
                _announcementSource = null;
            }
        }

        void LateUpdate()
        {
            if (!Application.isPlaying)
                return;

            ApplyCurrentScreen();
            TickNote(Time.unscaledDeltaTime);
            if (_scoreSource != null && _scoreSource.IsDemo)
            {
                _sessionClock += Time.unscaledDeltaTime;
                if (_sessionClock >= SessionCheckSeconds)
                {
                    _sessionClock = 0f;
                    ChooseScoreSource();
                }
            }

            PresentScore();
            PresentCountdown(false);
        }

        /// <summary>
        /// The score's source: the signed-in session's getMyCompanyState when the approved local emulator is
        /// ready, else the demo values. A live source reads once each time the screen is shown.
        /// </summary>
        void ChooseScoreSource()
        {
            var live = ClientFacilityFunctionsInvoker.SessionReady();
            if (live)
            {
                if (_scoreSource == null || _scoreSource.IsDemo)
                    _scoreSource = CompanyScoreSource.Live();
                _scoreSource.Refresh();
                // Merkez is the map's facility read: read again if the sign-in read did not land.
                MapFacilityWarehouseRead.TryRefresh();
            }
            else if (_scoreSource == null || !_scoreSource.IsDemo)
            {
                _scoreSource = CompanyScoreSource.Demo();
            }
        }

        /// <summary>Binds a score source by hand (tests): the screen shows it on its next present.</summary>
        internal void BindScore(CompanyScoreSource source)
        {
            _scoreSource = source;
            _hasPresented = false;
            PresentScore();
        }

        /// <summary>"Try again": reads the company and economy again (reads only, never a command).</summary>
        public void Retry()
        {
            if (_scoreSource != null)
                _scoreSource.Refresh();
            MapFleetStateRead.TryRefresh();
            MapFacilityWarehouseRead.TryRefresh();
            _hasPresented = false;
            PresentScore();
        }

        /// <summary>
        /// Writes the card's values when one of them, or the language, changed (and again while a label waits for
        /// its table): "—" where nothing was read, never a guess.
        /// </summary>
        public void PresentScore()
        {
            if (_tileValues[TileScore] == null)
                return;

            var culture = LocaleService.CurrentCulture;
            var score = default(ClientCompanyScore);
            var hasScore = _scoreSource != null && _scoreSource.TryGetScore(out score);
            var name = string.Empty;
            var hasName = _scoreSource != null && _scoreSource.TryGetName(out name);
            var hasEconomy = TryEconomy(out var economy);
            var founded = default(System.DateTime);
            var hasFounded = _scoreSource != null && _scoreSource.TryGetFoundedUtc(out founded);
            var fleet = MapFleetStore.Current;
            var fleetReady = fleet.Status == MapFleetStatus.Ready && fleet.Assets != null;
            var hq = HeadquartersCity();
            var failed = _scoreSource != null && _scoreSource.Failed;
            // Without a session the demo company fills the card, marked "Demo". With one, or while one may be on its way,
            // no demo value shows: not here and not from the demo score.
            var demo = _scoreSource != null && _scoreSource.IsDemo && MapTopHud.DemoCompany();
            var trucks = fleetReady ? Count(fleet, MapFleetKind.Truck) : -1;
            var drivers = fleetReady ? Count(fleet, MapFleetKind.Driver) : -1;
            if (demo)
            {
                name = MapDispatchDemo.CompanyName;
                hasName = true;
                economy = MapTopHud.DemoEconomy;
                hasEconomy = true;
                founded = MapDispatchDemo.FoundedUtc;
                hasFounded = true;
                trucks = MapDispatchDemo.OwnTrucks + MapShopDemo.TrucksBought;
                drivers = MapDispatchDemo.OwnDrivers + MapShopDemo.DriversHired;
                hq = DemoHeadquarters();
            }
            else if (Application.isPlaying && _scoreSource != null && _scoreSource.IsDemo)
            {
                hasScore = false;
                score = default;
            }

            // The badge follows the backend's founder field; the demo has it only for the sample from the Editor menu.
            var founder = demo ? FounderWelcome.Demo : _scoreSource != null && _scoreSource.TryGetFounder(out _);
            var packBadge = string.Empty;
            if (demo)
                packBadge = MapPackShopStore.Current.OwnedBadgePack;
            else if (_scoreSource != null)
                _scoreSource.TryGetPackBadge(out packBadge);
            var labelsMissing = _tileLabels[TileScore].text.Length == 0 || _dailyLabel.text.Length == 0 || _title.text.Length == 0;
            var key = new PresentKey(LocaleService.CurrentCode, hasScore, score, hasName ? name : null, hasEconomy, economy, hasFounded ? founded.Ticks : 0L, fleet, hq, failed, demo ? 1 + trucks * 64 + drivers : 0, founder, packBadge);
            if (!labelsMissing && _hasPresented && key.Same(_presented))
            {
                // The Daily card's source is not part of the key: a source bound since the last present (the demo,
                // or a live read that landed) still shows its countdown.
                PresentCountdown(false);
                return;
            }
            _presented = key;
            _hasPresented = true;

            var missing = LocalizedFormatting.Missing;
            _title.text = Shell(ShellContent.CompanyHeading);
            _tileLabels[TileScore].text = Ops(OpsContent.CompanyScoreTotal);
            _tileLabels[TileWeekly].text = Ops(OpsContent.CompanyScoreWeekly);
            _tileLabels[TileTrucks].text = Ops(OpsContent.FleetTabTrucks);
            _tileLabels[TileDrivers].text = Ops(OpsContent.FleetTabDrivers);
            _tileValues[TileScore].text = hasScore && culture != null ? score.Total.ToString("N0", culture) : missing;
            _tileValues[TileWeekly].text = hasScore && culture != null ? score.Weekly.ToString("N0", culture) : missing;
            _tileValues[TileTrucks].text = trucks >= 0 && culture != null ? trucks.ToString("N0", culture) : missing;
            _tileValues[TileDrivers].text = drivers >= 0 && culture != null ? drivers.ToString("N0", culture) : missing;

            _name.text = hasName ? name : missing;
            _demo.text = demo ? Ops(OpsContent.FacilityDemo) : string.Empty;
            SetActive(_demoPlate.gameObject, _demo.text.Length > 0);
            _founder.text = founder ? Ops(OpsContent.FounderBadge) : string.Empty;
            SetActive(_founderPlate.gameObject, _founder.text.Length > 0);
            _pack.text = packBadge.Length > 0 ? MapPackCopy.Name(packBadge) : string.Empty;
            SetActive(_packPlate.gameObject, _pack.text.Length > 0);
            var level = hasEconomy && economy.Level > 0 && culture != null ? economy.Level.ToString("N0", culture) : missing;
            _level.text = OverlayWidgets.Format(Ops(OpsContent.CompanyLevel), level);
            var xp = hasEconomy && culture != null ? economy.Xp.ToString("N0", culture) : missing;
            _xp.text = OverlayWidgets.Format(Ops(OpsContent.CompanyXp), xp);
            // The backend's level band; an older backend sends none and the bar keeps its place, empty.
            _xpFill.anchorMax = new Vector2(hasEconomy ? economy.LevelProgress : 0f, 1f);
            _hqLabel.text = Ops(OpsContent.CompanyHq);
            _hqValue.text = hq.Length > 0 ? hq : missing;
            _foundedLabel.text = Ops(OpsContent.CompanyFounded);
            _foundedValue.text = hasFounded && culture != null ? LocalizedFormatting.GameDate(founded, culture) : missing;

            _dailyLabel.text = Ops(OpsContent.CompanyDaily);
            _soonText = Shell(ShellContent.CompanySoon);
            var market = Shell(ShellContent.CompanyMarket);
            _marketLabel.text = market.Length > 0 && _soonText.Length > 0 ? market + " · " + _soonText : market;

            _errorText.text = Ops(OpsContent.CompanyError);
            _retry.GetComponent<UiButtonFace>().Label.text = Ops(OpsContent.FleetRetry);
            SetActive(_errorIcon.gameObject, failed);
            SetActive(_errorText.gameObject, failed);
            SetActive(_retry.gameObject, failed);
            PresentCountdown(true);
            if (_width >= 0)
            {
                PlaceHeader();
                PlaceDemo();
            }
        }

        string _demoHq = string.Empty;
        string _demoHqLocale;

        /// <summary>The demo company's city in the map's table, looked up once per language.</summary>
        string DemoHeadquarters()
        {
            if (_demoHq.Length == 0 || _demoHqLocale != LocaleService.CurrentCode)
            {
                _demoHqLocale = LocaleService.CurrentCode;
                _demoHq = FacilityHud.Lookup(MapContent.Table, MapContent.CityKey(MapDispatchDemo.HomeCity));
            }

            return _demoHq;
        }

        /// <summary>Level and XP: the Company screen's own read, else the map's trusted read; false without either.</summary>
        bool TryEconomy(out ClientEconomyState economy)
        {
            if (_scoreSource != null && _scoreSource.TryGetEconomy(out economy))
                return true;
            economy = MapCompanyStore.Economy;
            return MapCompanyStore.HasTrusted && economy.EconomyReady;
        }

        /// <summary>The owned facility's city as the map's table names it; empty when none was read. Looked up again only when the store changed.</summary>
        string HeadquartersCity()
        {
            var version = MapWarehouseStore.Version;
            if (version != _hqVersion || _hqLocale != LocaleService.CurrentCode)
            {
                _hqVersion = version;
                _hqLocale = LocaleService.CurrentCode;
                _hq = FindHeadquarters();
            }

            return _hq;
        }

        string _hqLocale;

        static string FindHeadquarters()
        {
            var warehouses = MapWarehouseStore.Current;
            if (warehouses.Items == null)
                return string.Empty;
            for (var i = 0; i < warehouses.Items.Length; i++)
            {
                var item = warehouses.Items[i];
                if (!item.Owned || string.IsNullOrEmpty(item.CityId))
                    continue;
                var key = MapContent.CityKey(item.CityId);
                var text = FacilityHud.Lookup(MapContent.Table, key);
                return text.Length > 0 && text != key ? text : string.Empty;
            }

            return string.Empty;
        }

        static int Count(MapFleetSnapshot fleet, MapFleetKind kind)
        {
            var n = 0;
            for (var i = 0; i < fleet.Assets.Length; i++)
            {
                if (fleet.Assets[i].Kind == kind)
                    n++;
            }

            return n;
        }

        /// <summary>
        /// The Daily card's countdown to the next day (UTC+3, from the server's times): rewritten when the shown
        /// minute changes (the last minute by the second), "—" while the state is unknown.
        /// </summary>
        void PresentCountdown(bool force)
        {
            if (_dailyCountdown == null)
                return;
            var source = _daily != null ? _daily.Source : null;
            var second = -1L;
            if (source != null && source.TryGetState(out var state) && state != null && state.DailyReady)
            {
                var seconds = source.ResetSeconds(Application.isPlaying ? Time.realtimeSinceStartup : 0f);
                second = seconds < 0d ? -1L : (long)System.Math.Ceiling(seconds);
            }

            // Whole minutes are enough; the last minute shows seconds.
            var shown = second < 0L ? -1L : second >= 60L ? (second + 59L) / 60L * 60L : second;
            if (!force && shown == _countdownSecond)
                return;
            _countdownSecond = shown;
            if (shown < 0L)
            {
                _dailyCountdown.text = LocalizedFormatting.Missing;
                return;
            }

            var left = System.TimeSpan.FromSeconds(shown);
            _dailyCountdown.text = OverlayWidgets.Format(Ops(OpsContent.DailyReset), LocalizedFormatting.Duration(left, LocaleService.CurrentCulture));
        }

        /// <summary>The Daily screen's source without opening it, so the card can count down: live with a session, else the demo.</summary>
        void EnsureDailySource()
        {
            if (_daily == null)
                return;
            var live = ClientFacilityFunctionsInvoker.SessionReady();
            if (live && (_daily.Source == null || _daily.Source.IsDemo))
            {
                // The card counts down from this source before the Daily screen is ever opened, so it reads once
                // now (opening the screen reads again; the source keeps one read in flight).
                var source = new DailyLiveSource();
                _daily.Bind(source);
                source.Refresh();
            }
            else if (!live && (_daily.Source == null || !_daily.Source.IsDemo))
                _daily.BindDemo();
        }

        /// <summary>
        /// Opens the Daily screen: the signed-in session's getMyDailyState on the approved local emulator,
        /// else the demo. Claims stay single intents; while live commands are off they answer LIVE_HOLD.
        /// </summary>
        public void OpenDaily()
        {
            if (_daily == null)
                return;

            EnsureDailySource();
            if (_width >= 0)
                _daily.Apply(_width, _height, _safe);
            _daily.Open();
        }

        /// <summary>
        /// The locked Marketplace: no screen opens and nothing is sent; a short note says player-to-player
        /// vehicle trading arrives in March. A second tap restarts the note's timer.
        /// </summary>
        public void ShowMarketNote()
        {
            if (_note == null)
                return;

            _noteText.text = Shell(ShellContent.CompanyMarketNote);
            _noteLeft = NoteSeconds;
            _noteGroup.alpha = 1f;
            _note.gameObject.SetActive(true);
            _note.SetAsLastSibling();
        }

        /// <summary>Counts the note down; it fades over its last moments and then hides (tests drive it).</summary>
        internal void TickNote(float seconds)
        {
            if (_note == null || !_note.gameObject.activeSelf)
                return;

            if (_noteText.text.Length == 0)
                _noteText.text = Shell(ShellContent.CompanyMarketNote);
            _noteLeft -= Mathf.Max(0f, seconds);
            if (_noteLeft <= 0f)
            {
                _note.gameObject.SetActive(false);
                return;
            }

            _noteGroup.alpha = Mathf.Clamp01(_noteLeft / NoteFadeSeconds);
        }

        /// <summary>Hides the leaderboard notice for the rest of the session.</summary>
        public void DismissAnnouncement()
        {
            LeaderboardNoticeDismissed = true;
            if (_announcement != null)
                _announcement.gameObject.SetActive(false);
            if (_width >= 0)
                Apply(_width, _height, _safe);
        }

        // ---------------------------------------------------------------- Build

        public void BuildIfNeeded()
        {
            if (_built)
                return;

            _built = true;
            ShellEventSystem.Ensure(gameObject.scene, Application.isPlaying);
            var font = ShellWidgets.Builtin();
            var root = transform as RectTransform;
            if (root == null)
                return;

            ShellWidgets.UseLandscapeReference(this);
            _background = root.GetComponent<Image>();
            if (_background == null)
                _background = root.gameObject.AddComponent<Image>();
            _background.color = ShellPalette.Background;
            _background.raycastTarget = false;

            // Everything on the screen's own layer, placed from screen-pixel rects (CompanyShellLayout).
            _safeRoot = OverlayWidgets.Node(root, "Safe");
            OverlayWidgets.Stretch(_safeRoot);
            // Demo values until a signed-in session is found (OnEnable, then every SessionCheckSeconds).
            _scoreSource = CompanyScoreSource.Demo();
            const float unit = 1f;
            BuildStrip(unit);
            BuildCard(unit);

            _topBar = ShellTopBar.Build(root, font);
            _tabBar = AppTabBar.Attach(root);
            if (_tabBar != null)
                _tabBar.SetActive(AppTab.Company);
            _daily = DailyPanel.Attach(root, font);
            BuildMarketNote(root, font);

            if (_announcementBody != null)
                _announcementBody.text = Ops(OpsContent.CompanyLeaderboardNotice);
            _announcementSource = new LocalizedString(OpsContent.Table, OpsContent.CompanyLeaderboardNotice);
            PresentScore();
        }

        /// <summary>The season notice: a thin glass strip with its icon, one line and a close button.</summary>
        void BuildStrip(float unit)
        {
            _announcement = UiGlass.Chip(_safeRoot, StripName, unit, UiMetrics.RadiusChip, out var fill);
            fill.color = Opaque(MapHudPalette.Glass);
            Track(fill, UiMetrics.RadiusChip);
            _announcementIcon = UiGlass.Icon(_announcement, "Pip", UiIcons.Announcement, UiMetrics.IconRow, MapHudPalette.Cyan, unit);
            _announcementBody = UiGlass.Label(_announcement, "Text", UiType.Secondary, unit);
            _announcementClose = UiButtons.Icon(_announcement, "Close", UiIcons.Close, unit);
            _announcement.gameObject.SetActive(!LeaderboardNoticeDismissed);
        }

        /// <summary>The card: Fleet's panel glass with an opaque fill, then its title row, identity, tiles and the two actions.</summary>
        void BuildCard(float unit)
        {
            _card = UiGlass.Panel(_safeRoot, CardName, unit, out _cardFill);
            _cardFill.color = Opaque(MapHudPalette.Glass);

            _title = UiGlass.Label(_card, "CompanyTitle", UiType.PanelTitle, unit);
            _errorIcon = UiGlass.Icon(_card, "ErrorIcon", UiIcons.Offline, UiMetrics.IconRow, MapHudPalette.Warn, unit);
            _errorText = UiGlass.Label(_card, "ErrorText", UiType.Secondary, unit);
            _errorText.color = MapHudPalette.Warn;
            _retry = UiButtons.Secondary(_card, RetryName, unit);
            SetActive(_errorIcon.gameObject, false);
            SetActive(_errorText.gameObject, false);
            SetActive(_retry.gameObject, false);

            // Identity: the picture well (the company icon, as Fleet's detail shows its asset), name, level and XP.
            var wellImage = OverlayWidgets.Image(_card, "Motif", MapHudPalette.Well, false, false);
            Track(wellImage, UiMetrics.RadiusBadge);
            _well = (RectTransform)wellImage.transform;
            _wellIcon = UiGlass.Icon(_well, "Icon", UiIcons.Company, UiMetrics.IconReward, MapHudPalette.Cyan, unit);
            _name = UiGlass.Label(_card, "CompanyName", UiType.PanelTitle, unit);
            _founderPlate = UiGlass.Badge(_card, "FounderPlate", unit, out var founderFill);
            Track(founderFill, UiMetrics.RadiusBadge);
            _founderIcon = UiGlass.Icon(_founderPlate, "Icon", UiIcons.SpeedPremium, FounderIcon, MapHudPalette.Cyan, unit);
            _founder = UiGlass.Label(_founderPlate, "Founder", UiType.BadgeStrong, unit);
            _founderPlate.gameObject.SetActive(false);
            _packPlate = UiGlass.Badge(_card, "PackPlate", unit, out var packFill);
            Track(packFill, UiMetrics.RadiusBadge);
            _packIcon = UiGlass.Icon(_packPlate, "Icon", UiIcons.City, FounderIcon, MapHudPalette.Cyan, unit);
            _pack = UiGlass.Label(_packPlate, "Pack", UiType.BadgeStrong, unit);
            _packPlate.gameObject.SetActive(false);
            _demoPlate = UiGlass.Badge(_card, "DemoPlate", unit, out var demoFill);
            Track(demoFill, UiMetrics.RadiusBadge);
            _demo = UiGlass.Label(_demoPlate, "Demo", UiType.Badge, unit);
            _demo.alignment = TextAnchor.MiddleCenter;
            OverlayWidgets.Stretch(_demo.rectTransform);
            _demoPlate.gameObject.SetActive(false);
            _level = UiGlass.Label(_card, "Level", UiType.CardTitleStrong, unit);
            _xp = UiGlass.Label(_card, "Xp", UiType.Secondary, unit);
            var track = OverlayWidgets.Image(_card, "XpTrack", MapHudPalette.Well, false, false);
            Track(track, XpBarRadius);
            _xpTrack = (RectTransform)track.transform;
            var fill = OverlayWidgets.Image(_xpTrack, "Fill", MapHudPalette.Cyan, false, false);
            Track(fill, XpBarRadius);
            _xpFill = (RectTransform)fill.transform;
            _xpFill.anchorMin = Vector2.zero;
            _xpFill.anchorMax = new Vector2(0f, 1f);
            _xpFill.offsetMin = Vector2.zero;
            _xpFill.offsetMax = Vector2.zero;
            _hqIcon = UiGlass.Icon(_card, "HqIcon", UiIcons.Pin, UiMetrics.IconNav, MapHudPalette.InkMuted, unit);
            _foundedIcon = UiGlass.Icon(_card, "FoundedIcon", UiIcons.Destination, UiMetrics.IconNav, MapHudPalette.InkMuted, unit);
            _hqLabel = UiGlass.Label(_card, "HqLabel", UiType.Label, unit);
            _hqValue = UiGlass.Label(_card, "HqValue", UiType.Body, unit);
            _foundedLabel = UiGlass.Label(_card, "FoundedLabel", UiType.Label, unit);
            _foundedValue = UiGlass.Label(_card, "FoundedValue", UiType.Body, unit);

            for (var i = 0; i < _tiles.Length; i++)
            {
                _tiles[i] = InnerCard(_card, TileNames[i], false, unit);
                _tileLabels[i] = UiGlass.Label(_tiles[i], "Label", UiType.Label, unit);
                _tileValues[i] = UiGlass.Label(_tiles[i], "Value", UiType.PanelTitle, unit);
                _tileValues[i].text = LocalizedFormatting.Missing;
                _tileIcons[i] = UiGlass.Icon(_tiles[i], "Icon", TileIcons[i], UiMetrics.IconNav, MapHudPalette.Cyan, unit);
            }

            var daily = InnerCard(_card, "Daily", true, unit);
            _dailyButton = daily.GetComponent<Button>();
            _dailyIcon = UiGlass.Icon(daily, "Icon", UiIcons.Daily, UiMetrics.IconNav, MapHudPalette.Cyan, unit);
            _dailyLabel = UiGlass.Label(daily, "Label", UiType.CardTitleStrong, unit);
            _dailyCountdown = UiGlass.Label(daily, "Countdown", UiType.Secondary, unit);
            _dailyCountdown.text = LocalizedFormatting.Missing;

            var market = InnerCard(_card, "Market", true, unit);
            _marketButton = market.GetComponent<Button>();
            _marketIcon = UiGlass.Icon(market, "Icon", UiIcons.Lock, UiMetrics.IconNav, MapHudPalette.InkMuted, unit);
            _marketLabel = UiGlass.Label(market, "Label", UiType.CardTitle, unit);
            _marketLabel.color = MapHudPalette.InkMuted;
        }

        /// <summary>
        /// A card inside the panel (<see cref="UiGlass.Card"/>'s look: one tone lighter, quiet line). As a button its
        /// own plate takes the touch and nothing inside it does.
        /// </summary>
        RectTransform InnerCard(Transform parent, string name, bool button, float unit)
        {
            var plate = OverlayWidgets.Image(parent, name, MapHudPalette.CardGlass, false, button);
            Track(plate, UiMetrics.RadiusCard);
            var line = UiGlass.Outline(plate.transform, MapHudPalette.LineQuiet, UiMetrics.RadiusCard, UiMetrics.LineWidth, unit);
            Track(line, UiMetrics.RadiusCard);
            if (button)
            {
                var action = plate.gameObject.AddComponent<Button>();
                action.targetGraphic = plate;
                var colors = action.colors;
                colors.normalColor = Color.white;
                colors.highlightedColor = Color.white;
                colors.pressedColor = MapHudPalette.Pressed;
                colors.selectedColor = Color.white;
                action.colors = colors;
            }

            return (RectTransform)plate.transform;
        }

        /// <summary>The Marketplace note: a pill above the tab bar, hidden until the button is tapped. No button of its own.</summary>
        void BuildMarketNote(RectTransform root, Font font)
        {
            var item = new GameObject("MarketNote", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
            item.transform.SetParent(root, false);
            ShellWidgets.Mark(item);
            var face = item.GetComponent<Image>();
            face.sprite = MapHudGlyphs.Rounded();
            face.type = Image.Type.Sliced;
            face.color = ShellPalette.CardRaised;
            face.raycastTarget = false;
            var outline = item.AddComponent<Outline>();
            outline.effectColor = ShellPalette.BorderStrong;
            outline.effectDistance = new Vector2(2f, -2f);
            _note = (RectTransform)item.transform;
            _noteGroup = item.GetComponent<CanvasGroup>();
            _noteGroup.blocksRaycasts = false;
            _noteGroup.interactable = false;
            _noteText = OverlayWidgets.Label(item.transform, "Text", font, FontStyle.Bold, ShellPalette.Text, TextAnchor.MiddleCenter);
            OverlayWidgets.Stretch(_noteText.rectTransform);
            item.SetActive(false);
        }

        void Track(Image image, float radiusPoints)
        {
            if (image == null)
                return;
            if (image.sprite == null)
                UiShapes.Round(image, UiShapes.Fill(), radiusPoints);
            _rounded.Add(new KeyValuePair<Image, float>(image, radiusPoints));
        }

        // ---------------------------------------------------------------- Layout

        public void Apply(float screenWidth, float screenHeight, Rect safeArea)
        {
            BuildIfNeeded();
            var showNotice = !LeaderboardNoticeDismissed;
            if (_announcement != null && _announcement.gameObject.activeSelf != showNotice)
                _announcement.gameObject.SetActive(showNotice);
            var m = CompanyShellLayout.Evaluate(screenWidth, screenHeight, safeArea, showNotice);
            Refit(m.Unit);
            Place(m);
            if (_topBar != null)
                _topBar.Apply(screenWidth, screenHeight, safeArea);
            if (_tabBar != null)
                _tabBar.Apply(screenWidth, screenHeight, safeArea);
            if (_daily != null)
                _daily.Apply(screenWidth, screenHeight, safeArea);
            PlaceMarketNote(screenWidth, screenHeight, safeArea, m);

            _width = screenWidth < 1f ? 0 : Mathf.RoundToInt(screenWidth);
            _height = screenHeight < 1f ? 0 : Mathf.RoundToInt(screenHeight);
            _safe = safeArea;
            _layoutApplied = true;
            _metrics = m;
            _hasPresented = false;
            PresentScore();
        }

        CompanyShellLayout.Metrics _metrics;

        /// <summary>Corners, lines, icon and text sizes for <paramref name="unit"/> canvas units per point.</summary>
        void Refit(float unit)
        {
            if (Mathf.Abs(unit - _unit) < 0.0005f)
                return;
            _unit = unit;
            UiGlass.Refit(_card, UiMetrics.RadiusPanel, UiShapes.PanelShadowOffset, UiShapes.PanelShadowBlur, unit);
            UiGlass.Refit(_announcement, UiMetrics.RadiusChip, UiShapes.ChipShadowOffset, UiShapes.ChipShadowBlur, unit);
            for (var i = 0; i < _rounded.Count; i++)
            {
                var image = _rounded[i].Key;
                if (image != null)
                    image.pixelsPerUnitMultiplier = UiShapes.MasterRadius / Mathf.Max(0.01f, _rounded[i].Value * unit);
            }

            Size(_title, UiType.PanelTitle, unit);
            Size(_errorText, UiType.Secondary, unit);
            Size(_announcementBody, UiType.Secondary, unit);
            Size(_name, UiType.PanelTitle, unit);
            Size(_level, UiType.CardTitleStrong, unit);
            Size(_demo, UiType.Badge, unit);
            Size(_founder, UiType.BadgeStrong, unit);
            Icon(_founderIcon, FounderIcon, unit);
            Size(_pack, UiType.BadgeStrong, unit);
            Icon(_packIcon, FounderIcon, unit);
            Icon(_hqIcon, UiMetrics.IconNav, unit);
            Icon(_foundedIcon, UiMetrics.IconNav, unit);
            Size(_xp, UiType.Secondary, unit);
            Size(_hqLabel, UiType.Label, unit);
            Size(_hqValue, UiType.Body, unit);
            Size(_foundedLabel, UiType.Label, unit);
            Size(_foundedValue, UiType.Body, unit);
            for (var i = 0; i < _tiles.Length; i++)
            {
                Size(_tileLabels[i], UiType.Label, unit);
                Size(_tileValues[i], UiType.PanelTitle, unit);
                Icon(_tileIcons[i], UiMetrics.IconNav, unit);
            }

            Size(_dailyLabel, UiType.CardTitleStrong, unit);
            Size(_dailyCountdown, UiType.Secondary, unit);
            Size(_marketLabel, UiType.CardTitle, unit);
            Icon(_announcementIcon, UiMetrics.IconRow, unit);
            Icon(_errorIcon, UiMetrics.IconRow, unit);
            Icon(_wellIcon, UiMetrics.IconReward, unit);
            Icon(_dailyIcon, UiMetrics.IconNav, unit);
            Icon(_marketIcon, UiMetrics.IconNav, unit);

            // The kit's buttons take their sizes when they are made: make the close and retry buttons again at this unit.
            Discard(_announcementClose != null ? _announcementClose.gameObject : null);
            _announcementClose = UiButtons.Icon(_announcement, "Close", UiIcons.Close, unit);
            if (_announcementListening)
                _announcementClose.onClick.AddListener(DismissAnnouncement);
            var retryActive = _retry != null && _retry.gameObject.activeSelf;
            Discard(_retry != null ? _retry.gameObject : null);
            _retry = UiButtons.Secondary(_card, RetryName, unit);
            SetActive(_retry.gameObject, retryActive);
            if (_retryListening)
                _retry.onClick.AddListener(Retry);
        }

        static void Discard(GameObject item)
        {
            if (item == null)
                return;
            item.SetActive(false);
            item.transform.SetParent(null, false);
            if (Application.isPlaying)
                Destroy(item);
            else
                DestroyImmediate(item);
        }

        static void Size(Text text, UiTextStyle style, float unit)
        {
            if (text != null)
                text.fontSize = style.FontSize(unit);
        }

        static void Icon(Image image, float points, float unit)
        {
            if (image != null)
                image.rectTransform.sizeDelta = new Vector2(points * unit, points * unit);
        }

        void Place(CompanyShellLayout.Metrics m)
        {
            var scale = m.CanvasScale;
            var p = m.Point;
            if (_announcement != null && _announcement.gameObject.activeSelf)
            {
                OverlayWidgets.Place(_announcement, m.Announcement, scale);
                var band = m.Announcement;
                In(_announcementIcon.rectTransform, band, band, 10f, (band.height / p - UiMetrics.IconRow) * 0.5f, UiMetrics.IconRow, UiMetrics.IconRow, p, scale);
                var closeW = UiMetrics.MinTouch;
                In((RectTransform)_announcementClose.transform, band, band, band.width / p - closeW + (closeW - UiMetrics.IconButtonBox) * 0.5f, (band.height / p - UiMetrics.IconButtonBox) * 0.5f, UiMetrics.IconButtonBox, UiMetrics.IconButtonBox, p, scale);
                var textX = 10f + UiMetrics.IconRow + 8f;
                In(_announcementBody.rectTransform, band, band, textX, 0f, Mathf.Max(1f, band.width / p - textX - closeW - 4f), band.height / p, p, scale);
            }

            var card = m.Notice;
            OverlayWidgets.Place(_card, card, scale);

            // Identity: the well on the left, name / level / XP to its right, then headquarters and founded.
            var id = m.Identity;
            const float well = 56f;
            In(_well, card, id, 0f, 0f, well, well, p, scale);
            _wellIcon.rectTransform.anchoredPosition = Vector2.zero;
            var textX2 = well + 12f;
            var textW = Mathf.Max(1f, id.width / p - textX2);
            In(_name.rectTransform, card, id, textX2, 0f, textW, 24f, p, scale);
            In(_level.rectTransform, card, id, textX2, 28f, textW * 0.5f, 18f, p, scale);
            In(_xp.rectTransform, card, id, textX2 + textW * 0.5f, 28f, textW * 0.5f, 18f, p, scale);
            _xp.alignment = TextAnchor.MiddleRight;
            In(_xpTrack, card, id, textX2, 50f, textW, XpBarHeight, p, scale);
            var factW = id.width / p * 0.5f;
            const float factX = UiMetrics.IconNav + 8f;
            In(_hqIcon.rectTransform, card, id, 0f, 71f, UiMetrics.IconNav, UiMetrics.IconNav, p, scale);
            In(_hqLabel.rectTransform, card, id, factX, 64f, factW - factX - 8f, 15f, p, scale);
            In(_hqValue.rectTransform, card, id, factX, 80f, factW - factX - 8f, 18f, p, scale);
            In(_foundedIcon.rectTransform, card, id, factW, 71f, UiMetrics.IconNav, UiMetrics.IconNav, p, scale);
            In(_foundedLabel.rectTransform, card, id, factW + factX, 64f, factW - factX - 8f, 15f, p, scale);
            In(_foundedValue.rectTransform, card, id, factW + factX, 80f, factW - factX - 8f, 18f, p, scale);

            for (var i = 0; i < _tiles.Length; i++)
            {
                var tile = m.Tile(i);
                OverlayWidgets.PlaceIn(_tiles[i], card, tile, scale);
                var top = Mathf.Max(2f, (tile.height / p - 15f - 1f - 22f) * 0.5f);
                const float tileX = 10f + UiMetrics.IconNav + 8f;
                In(_tileIcons[i].rectTransform, tile, tile, 10f, (tile.height / p - UiMetrics.IconNav) * 0.5f, UiMetrics.IconNav, UiMetrics.IconNav, p, scale);
                In(_tileLabels[i].rectTransform, tile, tile, tileX, top, tile.width / p - tileX - 6f, 15f, p, scale);
                In(_tileValues[i].rectTransform, tile, tile, tileX, top + 16f, tile.width / p - tileX - 6f, 22f, p, scale);
            }

            var daily = m.DailyButton;
            OverlayWidgets.PlaceIn((RectTransform)_dailyButton.transform, card, daily, scale);
            var dailyTop = Mathf.Max(4f, (daily.height / p - 20f - 2f - 16f) * 0.5f);
            In(_dailyIcon.rectTransform, daily, daily, 12f, dailyTop, UiMetrics.IconNav, UiMetrics.IconNav, p, scale);
            In(_dailyLabel.rectTransform, daily, daily, 12f + UiMetrics.IconNav + 8f, dailyTop, daily.width / p - 40f - 12f, 20f, p, scale);
            In(_dailyCountdown.rectTransform, daily, daily, 12f + UiMetrics.IconNav + 8f, dailyTop + 22f, daily.width / p - 40f - 12f, 16f, p, scale);

            var market = m.MarketButton;
            OverlayWidgets.PlaceIn((RectTransform)_marketButton.transform, card, market, scale);
            In(_marketIcon.rectTransform, market, market, 12f, (market.height / p - UiMetrics.IconNav) * 0.5f, UiMetrics.IconNav, UiMetrics.IconNav, p, scale);
            In(_marketLabel.rectTransform, market, market, 12f + UiMetrics.IconNav + 8f, (market.height / p - 20f) * 0.5f, market.width / p - 40f - 12f, 20f, p, scale);
            _metrics = m;
            PlaceHeader();
            PlaceDemo();
        }

        const float FounderIcon = 13f;

        /// <summary>The Founder badge and the "Demo" mark right after the company's name.</summary>
        void PlaceDemo()
        {
            var m = _metrics;
            if (_demoPlate == null || m.CanvasScale < 0.0001f)
                return;
            var id = m.Identity;
            var unit = m.Unit;
            const float nameX = 56f + 12f;
            var idW = id.width / m.Point;
            var demo = _demoPlate.gameObject.activeSelf;
            var width = demo ? _demo.preferredWidth / unit + 14f : 0f;
            _name.fontSize = UiType.PanelTitle.FontSize(unit);
            var founder = _founderPlate.gameObject.activeSelf;
            var pack = _packPlate.gameObject.activeSelf;
            if (founder || pack)
            {
                const float gap = 6f;
                var right = idW - (demo ? width + gap : 0f);
                var founderW = founder ? BadgeWidth(_founder, unit) : 0f;
                var packW = pack ? BadgeWidth(_pack, unit) : 0f;
                var between = founder && pack ? gap : 0f;
                // A long name steps down until the badges fit beside it; the whole name always shows.
                var smallest = Mathf.RoundToInt(10f * unit);
                while (_name.fontSize > smallest && _name.preferredWidth / unit > right - founderW - between - packW - 8f - nameX)
                    _name.fontSize--;
                // Still too long for both: the Founder badge keeps its sign and leaves its word.
                if (founder && pack && _name.preferredWidth / unit > right - founderW - between - packW - 8f - nameX)
                    founderW = FounderIcon + 10f;
                var x0 = Mathf.Min(nameX + _name.preferredWidth / unit + 8f, right - founderW - between - packW);
                if (founder)
                    PlaceBadge(_founderPlate, _founderIcon, _founder, x0, founderW);
                if (pack)
                    PlaceBadge(_packPlate, _packIcon, _pack, x0 + founderW + between, packW);
                if (demo)
                    In(_demoPlate, m.Notice, id, x0 + founderW + between + packW + gap, (24f - UiMetrics.BadgeHeight) * 0.5f, width, UiMetrics.BadgeHeight, m.Point, m.CanvasScale);
                return;
            }

            if (!demo)
                return;
            var x = Mathf.Min(nameX + _name.preferredWidth / unit + 8f, idW - width);
            In(_demoPlate, m.Notice, id, x, (24f - UiMetrics.BadgeHeight) * 0.5f, width, UiMetrics.BadgeHeight, m.Point, m.CanvasScale);
        }

        const float BadgeTextX = 5f + FounderIcon + 4f;

        static float BadgeWidth(Text label, float unit)
        {
            return BadgeTextX + label.preferredWidth / unit + 7f;
        }

        void PlaceBadge(RectTransform badge, Image icon, Text label, float x, float w)
        {
            var m = _metrics;
            In(badge, m.Notice, m.Identity, x, (24f - UiMetrics.BadgeHeight) * 0.5f, w, UiMetrics.BadgeHeight, m.Point, m.CanvasScale);
            var plate = new Rect(0f, 0f, w * m.Point, UiMetrics.BadgeHeight * m.Point);
            In(icon.rectTransform, plate, plate, 5f, (UiMetrics.BadgeHeight - FounderIcon) * 0.5f, FounderIcon, FounderIcon, m.Point, m.CanvasScale);
            var words = w > BadgeTextX + 4f;
            label.enabled = words;
            if (words)
                In(label.rectTransform, plate, plate, BadgeTextX, 0f, w - BadgeTextX, UiMetrics.BadgeHeight, m.Point, m.CanvasScale);
        }

        /// <summary>The title row: "Company" on the left; on a failed read the message and "Try again" on the right.</summary>
        void PlaceHeader()
        {
            var m = _metrics;
            if (_card == null || m.CanvasScale < 0.0001f)
                return;
            var card = m.Notice;
            var header = m.Header;
            var p = m.Point;
            var scale = m.CanvasScale;
            var headerH = header.height / p;
            var unit = m.Unit;
            var titleW = Mathf.Min(header.width / p * 0.5f, _title.preferredWidth / unit + 4f);
            In(_title.rectTransform, card, header, 0f, 0f, titleW, headerH, p, scale);
            if (_retry == null || !_retry.gameObject.activeSelf)
                return;
            var face = _retry.GetComponent<UiButtonFace>();
            var retryW = Mathf.Max(110f, face.Label.preferredWidth / unit + 32f);
            var retryX = header.width / p - retryW;
            In((RectTransform)_retry.transform, card, header, retryX, (headerH - UiMetrics.SecondaryHeight) * 0.5f, retryW, UiMetrics.SecondaryHeight, p, scale);
            var textW = Mathf.Max(1f, retryX - titleW - 12f - UiMetrics.IconRow - 6f - 8f);
            var errorW = Mathf.Min(textW, _errorText.preferredWidth / unit + 2f);
            var errorX = retryX - 8f - errorW;
            In(_errorText.rectTransform, card, header, errorX, 0f, errorW, headerH, p, scale);
            In(_errorIcon.rectTransform, card, header, errorX - 6f - UiMetrics.IconRow, (headerH - UiMetrics.IconRow) * 0.5f, UiMetrics.IconRow, UiMetrics.IconRow, p, scale);
        }

        /// <summary>Places <paramref name="rect"/>, a child of the item at <paramref name="parent"/>, at a point offset from <paramref name="area"/>'s top-left (design points).</summary>
        static void In(RectTransform rect, Rect parent, Rect area, float x, float y, float w, float h, float p, float scale)
        {
            var screen = new Rect(area.xMin + x * p, area.yMax - (y + h) * p, Mathf.Max(0f, w) * p, Mathf.Max(0f, h) * p);
            OverlayWidgets.PlaceIn(rect, parent, screen, scale);
        }

        /// <summary>The Marketplace note's place and type: a pill above the tab bar; pure geometry so tests can check it.</summary>
        internal static void MarketNoteGeometry(
            float screenWidth,
            float screenHeight,
            Rect safeArea,
            CompanyShellLayout.Metrics metrics,
            out Rect noteScreen,
            out int noteFont)
        {
            var scale = metrics.CanvasScale;
            var point = MapCommandLayout.PointScale(screenWidth, screenHeight);
            // Caption type on up to two lines, in a pill above the tab bar.
            var frame = ShellFrameLayout.Frame(screenWidth, screenHeight, safeArea);
            noteFont = Mathf.Max(ShellTypography.Caption, Mathf.RoundToInt(13f * point / scale));
            var noteHeight = Mathf.Max(44f * point, noteFont * scale * 2.8f);
            var noteWidth = Mathf.Min(frame.width - 24f * point, 640f * point);
            noteScreen = new Rect(frame.center.x - noteWidth * 0.5f, frame.yMin + 10f * point, noteWidth, noteHeight);
        }

        void PlaceMarketNote(float screenWidth, float screenHeight, Rect safeArea, CompanyShellLayout.Metrics metrics)
        {
            if (_note == null)
                return;
            MarketNoteGeometry(screenWidth, screenHeight, safeArea, metrics, out var note, out var noteFont);
            var scale = metrics.CanvasScale;
            OverlayWidgets.Place(_note, note, scale);
            _noteText.fontSize = noteFont;
            var inset = 8f * MapCommandLayout.PointScale(screenWidth, screenHeight) / scale;
            _noteText.rectTransform.offsetMin = new Vector2(inset, 0f);
            _noteText.rectTransform.offsetMax = new Vector2(-inset, 0f);
        }

        void ApplyCurrentScreen()
        {
            var width = Screen.width;
            var height = Screen.height;
            var safe = Screen.safeArea;
            // The chips are as wide as their measured text, and text measures differently before the canvas
            // scaler has set its scale: lay out once more when that scale has changed since.
            var settled = _topBar == null || !_topBar.MeasuredAtAnotherScale;
            if (_layoutApplied && settled && width == _width && height == _height && safe == _safe)
                return;

            Apply(width, height, safe);
        }

        void Subscribe()
        {
            if (_subscribed)
                return;

            if (_announcementSource != null)
                _announcementSource.StringChanged += OnAnnouncement;
            if (_topBar != null)
                _topBar.Subscribe();
            _subscribed = true;
        }

        void Unsubscribe()
        {
            if (!_subscribed)
                return;

            if (_announcementSource != null)
                _announcementSource.StringChanged -= OnAnnouncement;
            if (_topBar != null)
                _topBar.Unsubscribe();
            _subscribed = false;
        }

        void OnAnnouncement(string value)
        {
            if (_announcementBody != null)
                _announcementBody.text = value ?? string.Empty;
        }

        static Color Opaque(Color color)
        {
            return new Color(color.r, color.g, color.b, 1f);
        }

        static void SetActive(GameObject item, bool active)
        {
            if (item != null && item.activeSelf != active)
                item.SetActive(active);
        }

        static string Ops(string key)
        {
            return FacilityHud.Lookup(OpsContent.Table, key);
        }

        static string Shell(string key)
        {
            return FacilityHud.Lookup(ShellContent.Table, key);
        }
    }
}
