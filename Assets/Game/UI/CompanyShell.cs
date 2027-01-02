using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Facility;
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
    /// through), laid out by <see cref="CompanyShellLayout"/>. It opens with the company's own depot at dusk
    /// (<see cref="CompanyPictures"/>, 25 Dec): as many trucks at its docks as the company owns (up to four) and its
    /// name on the board; on the picture's dark side "Company", the badges, the name, the level with its XP bar, the
    /// headquarters and the founding date. Under it stat tiles for the data the client really has (Company Score, this
    /// week, trucks, drivers), each with its picture. On the right Daily rewards with the picture of what waits (or of
    /// what tomorrow brings) and the countdown to the next day (it opens the <see cref="DailyPanel"/>) and the locked
    /// "Marketplace · Coming soon" (a short note says vehicle trading
    /// arrives in March; nothing opens or is sent). The season notice (v2.0: the weekly leaderboard returns in
    /// soon) is a thin strip above the card; its close button hides it for the session. Without data a value
    /// reads "—" in its place; the old "Not connected yet" box is gone. A failed read shows "Try again" on a plate over
    /// the picture.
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

        RectTransform _sceneCard;
        RectTransform _scene;
        RawImage _yard;
        RawImage _yardTrucks;
        Text _board;
        Image _sceneLeft;
        Image _sceneWords;
        Image _sceneEdge;
        Image _sceneRight;
        Image _sceneEnd;
        Image _sceneFoot;
        Image _sceneFloor;
        int _trucksShown;
        Text _name;
        Button _rename;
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
        readonly Image[] _tilePictures = new Image[CompanyShellLayout.TileCount];
        static readonly int[] TilePictures = { CompanyPictures.Score, CompanyPictures.Week, CompanyPictures.Truck, CompanyPictures.Driver };

        Button _dailyButton;
        Image _dailyLight;
        Image _dailyPicture;
        Text _dailyLabel;
        Text _dailyStatus;
        ClientDailyState _dailyShown;
        bool _dailyWaits;
        FacilityEffectsSettings _effects;
        Text _dailyCountdown;
        long _countdownSecond = long.MinValue;
        DailyPanel _daily;

        Button _marketButton;
        Image _marketIcon;
        Text _marketLabel;
        string _soonText = string.Empty;

        Image _errorPlate;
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
        /// <summary>What waits to be collected ("2 ready to collect"), else what tomorrow brings.</summary>
        public string DailyStatusText => _dailyStatus != null ? _dailyStatus.text : string.Empty;
        internal Image DailyPicture => _dailyPicture;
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
        internal Button RenameButton => _rename;

        /// <summary>The company's name on the depot's board; empty when none was read.</summary>
        public string BoardText => _board != null && _board.gameObject.activeSelf ? _board.text : string.Empty;
        internal Text BoardLabel => _board;

        /// <summary>How many trucks stand at the depot's docks in the picture (0 to <see cref="CompanyPictures.Docks"/>).</summary>
        public int TrucksShown => _trucksShown;
        internal RectTransform SceneRect => _scene;
        internal RectTransform XpTrack => _xpTrack;
        internal Text[] Words => new[] { _title, _name, _level, _xp, _hqLabel, _hqValue, _foundedLabel, _foundedValue };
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

        /// <summary>The badges' button on the picture, and their screen.</summary>
        internal Button BadgesButton => _badges;
        internal string BadgesText => _badges != null && _badges.gameObject.activeSelf ? _badgesCount.text : string.Empty;
        internal AchievementsPanel Badges => _badgesPanel;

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

            if (_badges != null && !_badgesListening)
            {
                _badges.onClick.AddListener(OpenBadges);
                _badgesListening = true;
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

            if (_badges != null && _badgesListening)
            {
                _badges.onClick.RemoveListener(OpenBadges);
                _badgesListening = false;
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
            if (OpenDailyOnArrival)
            {
                OpenDailyOnArrival = false;
                OpenDaily();
            }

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
            PresentBadges();
            Breathe();
        }

        /// <summary>
        /// The light behind a reward that waits swells and sinks slowly, as on the Daily screen: only the renderer's
        /// alpha moves. Effects quality Low keeps it still.
        /// </summary>
        void Breathe()
        {
            if (_dailyLight == null)
                return;
            var still = !_dailyWaits || !UiFeel.Celebration(UiFeel.Read(ref _effects));
            _dailyLight.canvasRenderer.SetAlpha(still ? 1f : 0.80f + 0.20f * Mathf.Sin(Time.unscaledTime * 2.2f));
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
                if (_badgeSource == null || _badgeSource.IsDemo)
                    BindBadges(AchievementSource.Live());
                _badgeSource.Refresh();
                // Merkez is the map's facility read: read again if the sign-in read did not land.
                MapFacilityWarehouseRead.TryRefresh();
            }
            else if (_scoreSource == null || !_scoreSource.IsDemo)
            {
                _scoreSource = CompanyScoreSource.Demo();
            }

            // As with the other demo values: none while a session may be on its way.
            if (!live && (_badgeSource == null || !_badgeSource.IsDemo) && MapTopHud.DemoCompany())
                BindBadges(AchievementSource.Demo());
        }

        /// <summary>The badges' source for the button and their screen (tests bind their own).</summary>
        internal void BindBadges(AchievementSource source)
        {
            _badgeSource = source;
            _badgesShown = -1;
            if (_badgesPanel != null)
                _badgesPanel.Bind(source);
        }

        /// <summary>
        /// The badges' button on the picture: the last badge earned (a new one in warm light, its number in amber), or the
        /// first to earn in shade, and how many are earned. Hidden while nothing was read, and while the picture says that a
        /// read failed.
        /// </summary>
        void PresentBadges()
        {
            if (_badges == null)
                return;
            var rows = default(ClientAchievement[]);
            var shown = _badgeSource != null && !_retry.gameObject.activeSelf && _badgeSource.TryGet(out rows);
            SetActive(_badges.gameObject, shown);
            if (!shown)
            {
                _badgesShown = -1;
                return;
            }

            if (_badgesShown == _badgeSource.Version && _badgesLocale == LocaleService.CurrentCode && _badgesLabel.text.Length > 0)
                return;
            _badgesShown = _badgeSource.Version;
            _badgesLocale = LocaleService.CurrentCode;
            var earned = 0;
            var all = 0;
            var last = 0;
            var isNew = false;
            for (var i = 0; i < rows.Length; i++)
            {
                if (AchievementCopy.Index(rows[i].Id) < 0)
                    continue;
                all++;
                if (!rows[i].Earned)
                    continue;
                earned++;
                var fresh = _badgeSource.IsNew(rows[i]);
                if (fresh || !isNew)
                    last = i;
                isNew |= fresh;
            }

            _badgesPicture.sprite = AchievementCopy.Picture(rows[last]);
            _badgesPicture.enabled = _badgesPicture.sprite != null;
            _badgesPicture.color = earned > 0 ? Color.white : AchievementsPanel.Shade;
            _badgesLight.color = isNew ? DailyPanel.AmberLight : DailyPanel.CyanLight;
            _badgesLabel.text = Ops(OpsContent.BadgesTitle);
            var culture = LocaleService.CurrentCulture;
            _badgesCount.text = AchievementCopy.Number(earned, culture) + " / " + AchievementCopy.Number(all, culture);
            _badgesCount.color = isNew ? MapHudPalette.Amber : MapHudPalette.Ink;
            if (_width >= 0)
                PlaceBadges();
        }

        /// <summary>At the picture's upper right, clear of the name on the depot's board; without its caption where that is too wide.</summary>
        void PlaceBadges()
        {
            var m = _metrics;
            if (_badges == null || m.CanvasScale < 0.0001f)
                return;
            const float words = 6f + BadgesPicture + 6f;
            var count = _badgesCount.preferredWidth / m.Unit + 1f;
            var caption = _badgesLabel.preferredWidth / m.Unit + 1f;
            var place = CompanyShellLayout.Badges(m, words + Mathf.Max(count, caption) + 10f, words + count + 10f, out var full);
            OverlayWidgets.PlaceIn((RectTransform)_badges.transform, m.Notice, place, m.CanvasScale);
            var h = place.height / m.Point;
            var w = place.width / m.Point;
            In(_badgesLight.rectTransform, place, place, 6f + (BadgesPicture - h) * 0.5f, 0f, h, h, m.Point, m.CanvasScale);
            In(_badgesPicture.rectTransform, place, place, 6f, (h - BadgesPicture) * 0.5f, BadgesPicture, BadgesPicture, m.Point, m.CanvasScale);
            SetActive(_badgesLabel.gameObject, full);
            In(_badgesLabel.rectTransform, place, place, words, 6f, w - words - 4f, 14f, m.Point, m.CanvasScale);
            In(_badgesCount.rectTransform, place, place, words, full ? 20f : (h - 18f) * 0.5f, w - words - 4f, 18f, m.Point, m.CanvasScale);
        }

        const float BadgesPicture = 36f;

        /// <summary>Opens the badges' screen; nothing is sent.</summary>
        public void OpenBadges()
        {
            if (_badgesPanel == null)
                return;
            if (_width >= 0)
                _badgesPanel.Apply(_width, _height, _safe);
            if (_badgesPanel.Open())
                _badgesShown = -1;
        }

        /// <summary>Binds a score source by hand (tests): the screen shows it on its next present.</summary>
        internal void BindScore(CompanyScoreSource source)
        {
            _scoreSource = source;
            _hasPresented = false;
            PresentScore();
        }

        /// <summary>The card that changes the company's name; the board over the docks shows the new one at once.</summary>
        void OpenRename()
        {
            if (_scoreSource == null || !_scoreSource.TryGetName(out var name) || !_scoreSource.TryGetNameChange(out var price))
                return;
            var source = _scoreSource;
            CompanyRenameDialog.Open(transform, name, price, result =>
            {
                source.TakeRename(result);
                if (this != null)
                    PresentScore();
            });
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
            _rename.GetComponent<UiButtonFace>().Label.text = Ops(OpsContent.RenameOpen);
            SetActive(_rename.gameObject, !demo && hasName && _scoreSource != null && _scoreSource.TryGetNameChange(out _));
            _board.text = hasName ? name : string.Empty;
            SetActive(_board.gameObject, _board.text.Length > 0);
            ShowTrucks(trucks);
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
            SetActive(_errorPlate.gameObject, failed);
            SetActive(_errorIcon.gameObject, failed);
            SetActive(_errorText.gameObject, failed);
            SetActive(_retry.gameObject, failed);
            PresentCountdown(true);
            if (_width >= 0)
            {
                PlaceHeader();
                PlaceName();
                PlaceBoard();
            }
        }

        /// <summary>The yard with the company's trucks in it; an unknown count shows it empty.</summary>
        void ShowTrucks(int trucks)
        {
            _trucksShown = Mathf.Clamp(trucks, 0, CompanyPictures.Docks);
            _yardTrucks.enabled = _trucksShown > 0 && _yardTrucks.texture != null;
            if (_trucksShown == 0)
                return;
            var cell = CompanyPictures.TrucksCell(_trucksShown);
            const float w = CompanyPictures.TrucksPartWidth * 2f;
            const float h = CompanyPictures.TrucksPartHeight * 2f;
            _yardTrucks.uvRect = new Rect(cell.x / w, cell.y / h, cell.width / w, cell.height / h);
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
                _hqLocale = LocaleService.LoadedCode(MapContent.Table);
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
            var state = default(ClientDailyState);
            var ready = source != null && source.TryGetState(out state) && state != null && state.DailyReady;
            PresentDaily(ready ? state : null, force);
            if (ready)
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

        /// <summary>
        /// What the Daily card promises: how many rewards wait to be collected, with the picture of the first of them in
        /// warm light; when none waits, tomorrow's login reward in cool light.
        /// </summary>
        void PresentDaily(ClientDailyState state, bool force)
        {
            if (!force && ReferenceEquals(state, _dailyShown))
                return;
            _dailyShown = state;
            var waits = DailyWaiting.CountOf(state);
            _dailyWaits = waits > 0;
            var culture = LocaleService.CurrentCulture;
            _dailyStatus.text = state == null || culture == null ? string.Empty
                : _dailyWaits ? OverlayWidgets.Format(Ops(OpsContent.CompanyDailyReady), waits.ToString("N0", culture))
                : DailyCopy.Tomorrow(state, culture);
            _dailyStatus.font = UiFonts.For(_dailyWaits);
            FitDailyStatus();
            _dailyStatus.color = _dailyWaits ? MapHudPalette.Amber : MapHudPalette.InkSecondary;
            _dailyPicture.sprite = DailyPictures.Waiting(state);
            _dailyPicture.enabled = _dailyPicture.sprite != null;
            _dailyPicture.color = _dailyWaits ? Color.white : DailyPanel.Waiting;
            _dailyLight.color = _dailyWaits ? DailyPanel.AmberLight : DailyPanel.CyanLight;
        }

        /// <summary>"Tomorrow 10,000 LGC + 5 Gold" steps down to the smallest reading size where 13 points are too wide.</summary>
        void FitDailyStatus()
        {
            if (_unit > 0f && _width >= 0)
                MapPackWidgets.FitLine(_dailyStatus, DailyStatusStyle.FontSize(_unit), UiType.MinPoints, _unit);
        }

        /// <summary>The next arrival on this screen opens the Daily screen (the map's goal card was tapped); taken once.</summary>
        internal static bool OpenDailyOnArrival { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ForgetArrival()
        {
            OpenDailyOnArrival = false;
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
            _badgesPanel = AchievementsPanel.Attach(root);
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
            BuildScene(unit);

            var badges = InnerCard(_card, "Badges", true, unit);
            _badges = badges.GetComponent<Button>();
            _badges.GetComponent<Image>().color = BadgesBack;
            _badgesLight = OverlayWidgets.Image(badges, "Light", DailyPanel.CyanLight, false, false);
            _badgesLight.sprite = UiShapes.Light();
            _badgesPicture = Picture(badges, null);
            _badgesLabel = UiGlass.Label(badges, "Label", UiType.Label, unit);
            _badgesLabel.color = MapHudPalette.InkSecondary;
            _badgesCount = UiGlass.Label(badges, "Count", UiType.CardTitleStrong, unit);
            badges.gameObject.SetActive(false);

            _title = UiGlass.Label(_card, "CompanyTitle", UiType.Section, unit);
            _errorPlate = OverlayWidgets.Image(_card, "ErrorPlate", Opaque(MapHudPalette.Glass), false, false);
            Track(_errorPlate, UiMetrics.RadiusCard);
            _errorIcon = UiGlass.Icon(_card, "ErrorIcon", UiIcons.Offline, UiMetrics.IconRow, MapHudPalette.Warn, unit);
            _errorText = UiGlass.Label(_card, "ErrorText", UiType.Secondary, unit);
            _errorText.color = MapHudPalette.Warn;
            _errorText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _retry = UiButtons.Secondary(_card, RetryName, unit);
            SetActive(_errorPlate.gameObject, false);
            SetActive(_errorIcon.gameObject, false);
            SetActive(_errorText.gameObject, false);
            SetActive(_retry.gameObject, false);

            // Identity: name, level and XP on the picture's dark side.
            _name = UiGlass.Label(_card, "CompanyName", UiType.ScreenTitle, unit);
            BuildRename(unit);
            _founderPlate = UiGlass.Badge(_card, "FounderPlate", unit, out var founderFill);
            Track(founderFill, UiMetrics.RadiusBadge);
            _founderIcon = UiGlass.Icon(_founderPlate, "Icon", UiIcons.SpeedPremium, FounderIcon, MapHudPalette.Cyan, unit);
            var founderPicture = UiPictures.Get(UiPictures.FounderBadge);
            if (founderPicture != null)
            {
                _founderIcon.name = "Picture";
                _founderIcon.sprite = founderPicture;
                _founderIcon.color = Color.white;
            }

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
            _hqIcon = UiGlass.Icon(_card, "HqIcon", UiIcons.Pin, UiMetrics.IconInline, MapHudPalette.Cyan, unit);
            _foundedIcon = UiGlass.Icon(_card, "FoundedIcon", UiIcons.Destination, UiMetrics.IconInline, MapHudPalette.Cyan, unit);
            _hqLabel = UiGlass.Label(_card, "HqLabel", UiType.Label, unit);
            _hqValue = UiGlass.Label(_card, "HqValue", UiType.Body, unit);
            _foundedLabel = UiGlass.Label(_card, "FoundedLabel", UiType.Label, unit);
            _foundedValue = UiGlass.Label(_card, "FoundedValue", UiType.Body, unit);

            for (var i = 0; i < _tiles.Length; i++)
            {
                _tiles[i] = InnerCard(_card, TileNames[i], false, unit);
                _tileLabels[i] = UiGlass.Label(_tiles[i], "Label", UiType.Label, unit);
                _tileValues[i] = UiGlass.Label(_tiles[i], "Value", TileValueStyle, unit);
                _tileValues[i].text = LocalizedFormatting.Missing;
                _tilePictures[i] = Picture(_tiles[i], CompanyPictures.Get(TilePictures[i]));
            }

            var daily = InnerCard(_card, "Daily", true, unit);
            _dailyButton = daily.GetComponent<Button>();
            _dailyLight = OverlayWidgets.Image(daily, "Light", DailyPanel.CyanLight, false, false);
            _dailyLight.sprite = UiShapes.Light();
            _dailyPicture = Picture(daily, DailyPictures.Day(1));
            _dailyLabel = UiGlass.Label(daily, "Label", UiType.CardTitleStrong, unit);
            _dailyStatus = UiGlass.Label(daily, "Status", DailyStatusStyle, unit);
            _dailyCountdown = UiGlass.Label(daily, "Countdown", UiType.Secondary, unit);
            _dailyCountdown.text = LocalizedFormatting.Missing;

            var market = InnerCard(_card, "Market", true, unit);
            _marketButton = market.GetComponent<Button>();
            _marketIcon = UiGlass.Icon(market, "Icon", UiIcons.Lock, UiMetrics.IconNav, MapHudPalette.InkMuted, unit);
            _marketLabel = UiGlass.Label(market, "Label", UiType.CardTitle, unit);
            _marketLabel.color = MapHudPalette.InkMuted;
        }

        /// <summary>The badges' button lies on the picture: dark enough to read, the sky still showing through.</summary>
        static readonly Color BadgesBack = new Color(MapHudPalette.Glass.r, MapHudPalette.Glass.g, MapHudPalette.Glass.b, 0.82f);

        static readonly UiTextStyle TileValueStyle = new UiTextStyle(20f, 24f, true, MapHudPalette.Ink);
        static readonly UiTextStyle DailyStatusStyle = new UiTextStyle(13f, 16f, true, MapHudPalette.InkSecondary);

        static Image Picture(Transform parent, Sprite sprite)
        {
            var image = OverlayWidgets.Image(parent, "Picture", Color.white, false, false);
            image.sprite = sprite;
            image.enabled = sprite != null;
            image.preserveAspect = true;
            return image;
        }

        /// <summary>
        /// The depot's picture, cut to the card's round corner, under the card's own lines: the yard, the trucks in it, the
        /// company's name on the board, then the dark that the words stand on and that leads into the rest of the card.
        /// </summary>
        void BuildScene(float unit)
        {
            var back = Opaque(MapHudPalette.Glass);
            var plate = OverlayWidgets.Image(_card, "Depot", back, false, false);
            Track(plate, UiMetrics.RadiusPanel);
            plate.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            _sceneCard = plate.rectTransform;
            _sceneCard.SetSiblingIndex(_cardFill.transform.GetSiblingIndex() + 1);
            _scene = OverlayWidgets.Node(_sceneCard, "Scene");
            _scene.gameObject.AddComponent<RectMask2D>();
            _yard = MapPackWidgets.Picture(_scene, "Yard", Resources.Load<Texture2D>(CompanyPictures.EmptyYard), 0f, 0f, 1f, 1f, 0.5f, 0.5f, unit);
            _yard.uvRect = new Rect(0f, 0f, 1f, 1f);
            _yardTrucks = MapPackWidgets.Picture(_scene, "Trucks", Resources.Load<Texture2D>(CompanyPictures.Trucks), 0f, 0f, 1f, 1f, 0.5f, 0.5f, unit);
            _yardTrucks.enabled = false;
            _board = UiGlass.Label(_scene, "Board", UiType.PanelTitle, unit);
            _board.alignment = TextAnchor.MiddleCenter;
            _board.color = BoardInk;
            _board.gameObject.SetActive(false);
            var clear = back;
            clear.a = 0f;
            _sceneFoot = Shade("FootShade", clear, back, false);
            _sceneFloor = OverlayWidgets.Image(_sceneCard, "FloorShade", back, false, false);
            _sceneLeft = Shade("LeftShade", back, clear, true);
            var under = back;
            under.a = WordsDark;
            _sceneWords = OverlayWidgets.Image(_sceneCard, "WordsShade", under, false, false);
            _sceneEdge = Shade("EdgeShade", under, clear, true);
            _sceneRight = Shade("RightShade", clear, back, true);
            _sceneEnd = OverlayWidgets.Image(_sceneCard, "EndShade", back, false, false);
        }

        /// <summary>How much of the picture the words' column covers: enough that a lit window behind a word never competes with it.</summary>
        const float WordsDark = 0.80f;

        /// <summary>The lit letters on the depot's board.</summary>
        static readonly Color BoardInk = new Color(0.86f, 0.96f, 1f, 0.96f);

        /// <summary>A strip that goes from one colour to the other, downwards or (<paramref name="sideways"/>) to the right.</summary>
        Image Shade(string name, Color from, Color to, bool sideways)
        {
            var image = OverlayWidgets.Image(_sceneCard, name, Color.white, false, false);
            var gradient = image.gameObject.AddComponent<UiVerticalGradient>();
            if (sideways)
                gradient.SetSideways(from, to);
            else
                gradient.Set(from, to);
            return image;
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
            if (_badgesPanel != null)
                _badgesPanel.Apply(screenWidth, screenHeight, safeArea);
            PlaceMarketNote(screenWidth, screenHeight, safeArea, m);

            _width = screenWidth < 1f ? 0 : Mathf.RoundToInt(screenWidth);
            _height = screenHeight < 1f ? 0 : Mathf.RoundToInt(screenHeight);
            _safe = safeArea;
            _layoutApplied = true;
            _metrics = m;
            _hasPresented = false;
            PresentScore();
            _badgesShown = -1;
            PresentBadges();
        }

        CompanyShellLayout.Metrics _metrics;
        Button _badges;
        Image _badgesLight;
        Image _badgesPicture;
        Text _badgesLabel;
        Text _badgesCount;
        AchievementsPanel _badgesPanel;
        AchievementSource _badgeSource;
        string _badgesLocale;
        int _badgesShown = -1;
        bool _badgesListening;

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

            Size(_title, UiType.Section, unit);
            Size(_errorText, UiType.Secondary, unit);
            Size(_announcementBody, UiType.Secondary, unit);
            Size(_name, UiType.ScreenTitle, unit);
            Size(_level, UiType.CardTitleStrong, unit);
            Size(_demo, UiType.Badge, unit);
            Size(_founder, UiType.BadgeStrong, unit);
            Icon(_founderIcon, FounderSign, unit);
            Size(_pack, UiType.BadgeStrong, unit);
            Icon(_packIcon, FounderIcon, unit);
            Icon(_hqIcon, UiMetrics.IconInline, unit);
            Icon(_foundedIcon, UiMetrics.IconInline, unit);
            Size(_xp, UiType.Secondary, unit);
            Size(_hqLabel, UiType.Label, unit);
            Size(_hqValue, UiType.Body, unit);
            Size(_foundedLabel, UiType.Label, unit);
            Size(_foundedValue, UiType.Body, unit);
            for (var i = 0; i < _tiles.Length; i++)
            {
                Size(_tileLabels[i], UiType.Label, unit);
                Size(_tileValues[i], TileValueStyle, unit);
            }

            Size(_dailyLabel, UiType.CardTitleStrong, unit);
            Size(_dailyStatus, DailyStatusStyle, unit);
            Size(_dailyCountdown, UiType.Secondary, unit);
            Size(_marketLabel, UiType.CardTitle, unit);
            Size(_badgesLabel, UiType.Label, unit);
            Size(_badgesCount, UiType.CardTitleStrong, unit);
            Icon(_announcementIcon, UiMetrics.IconRow, unit);
            Icon(_errorIcon, UiMetrics.IconRow, unit);
            Icon(_marketIcon, UiMetrics.IconNav, unit);

            // The kit's buttons take their sizes when they are made: make them again at this unit.
            var renameActive = _rename.gameObject.activeSelf;
            var renameWords = _rename.GetComponent<UiButtonFace>().Label.text;
            Discard(_rename.gameObject);
            BuildRename(unit);
            _rename.GetComponent<UiButtonFace>().Label.text = renameWords;
            SetActive(_rename.gameObject, renameActive);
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

        void BuildRename(float unit)
        {
            _rename = UiButtons.Link(_card, "Rename", unit);
            _rename.onClick.AddListener(OpenRename);
            _rename.gameObject.SetActive(false);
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

            PlaceScene(m);
            // The name stands at the top of the words' column (PlaceName); level, XP and the two facts at its foot.
            var id = m.Identity;
            var idW = id.width / p;
            var foot = id.height / p - FootHeight;
            In(_level.rectTransform, card, id, 0f, foot, idW * 0.5f, 18f, p, scale);
            In(_xp.rectTransform, card, id, idW * 0.5f, foot, idW * 0.5f, 18f, p, scale);
            _xp.alignment = TextAnchor.MiddleRight;
            In(_xpTrack, card, id, 0f, foot + 21f, idW, XpBarHeight, p, scale);
            var hqW = idW * 0.56f;
            const float factX = UiMetrics.IconInline + 4f;
            In(_hqIcon.rectTransform, card, id, 0f, foot + 36f, UiMetrics.IconInline, UiMetrics.IconInline, p, scale);
            In(_hqLabel.rectTransform, card, id, factX, foot + 35f, hqW - factX - 4f, 14f, p, scale);
            In(_hqValue.rectTransform, card, id, 0f, foot + 50f, hqW - 4f, 17f, p, scale);
            In(_foundedIcon.rectTransform, card, id, hqW, foot + 36f, UiMetrics.IconInline, UiMetrics.IconInline, p, scale);
            In(_foundedLabel.rectTransform, card, id, hqW + factX, foot + 35f, idW - hqW - factX, 14f, p, scale);
            In(_foundedValue.rectTransform, card, id, hqW, foot + 50f, idW - hqW, 17f, p, scale);

            for (var i = 0; i < _tiles.Length; i++)
            {
                var tile = m.Tile(i);
                OverlayWidgets.PlaceIn(_tiles[i], card, tile, scale);
                var tileW = tile.width / p;
                var tileH = tile.height / p;
                // The caption and the number keep their room; the picture takes what is left of the tile.
                var size = Mathf.Clamp(tileW - TileWords - 14f, 0f, Mathf.Min(tileH - 4f, 50f));
                var tileX = 4f + size + 6f;
                var top = Mathf.Max(2f, (tileH - 14f - 24f) * 0.5f);
                In(_tilePictures[i].rectTransform, tile, tile, 4f, (tileH - size) * 0.5f, size, size, p, scale);
                In(_tileLabels[i].rectTransform, tile, tile, tileX, top, tileW - tileX - 4f, 14f, p, scale);
                In(_tileValues[i].rectTransform, tile, tile, tileX, top + 14f, tileW - tileX - 4f, 24f, p, scale);
            }

            // Daily: three lines on the left, the reward's picture in its light on the right. With the whole column to
            // itself the title stands on top, the picture is larger under it and what waits is at the foot.
            var daily = m.DailyButton;
            OverlayWidgets.PlaceIn((RectTransform)_dailyButton.transform, card, daily, scale);
            var dailyW = daily.width / p;
            var dailyH = daily.height / p;
            var tall = dailyH >= DailyTall;
            var under = tall ? 12f + 20f : 0f;
            var picture = Mathf.Clamp(dailyW - 12f - DailyWords - 6f, 0f, dailyH - under - 8f);
            var pictureX = dailyW - picture - 4f;
            var pictureY = under + (dailyH - under - picture) * 0.5f;
            In(_dailyPicture.rectTransform, daily, daily, pictureX, pictureY, picture, picture, p, scale);
            var light = Mathf.Min(dailyH, picture * 1.3f);
            In(_dailyLight.rectTransform, daily, daily, pictureX + (picture - light) * 0.5f, Mathf.Min(pictureY + (picture - light) * 0.5f, dailyH - light), light, light, p, scale);
            var dailyTop = tall ? 12f : Mathf.Max(4f, (dailyH - 20f - 4f - 18f - 16f) * 0.5f);
            var statusTop = tall ? dailyH - 12f - 16f - 18f : dailyTop + 24f;
            In(_dailyLabel.rectTransform, daily, daily, 12f, dailyTop, tall ? dailyW - 24f : pictureX - 14f, 20f, p, scale);
            In(_dailyStatus.rectTransform, daily, daily, 12f, statusTop, pictureX - 14f, 18f, p, scale);
            In(_dailyCountdown.rectTransform, daily, daily, 12f, statusTop + 18f, pictureX - 14f, 16f, p, scale);

            var market = m.MarketButton;
            SetActive(_marketButton.gameObject, market.height > 0f);
            OverlayWidgets.PlaceIn((RectTransform)_marketButton.transform, card, market, scale);
            In(_marketIcon.rectTransform, market, market, 12f, (market.height / p - UiMetrics.IconNav) * 0.5f, UiMetrics.IconNav, UiMetrics.IconNav, p, scale);
            In(_marketLabel.rectTransform, market, market, 12f + UiMetrics.IconNav + 8f, (market.height / p - 20f) * 0.5f, market.width / p - 40f - 12f, 20f, p, scale);
            _metrics = m;
            PlaceHeader();
            PlaceName();
            PlaceBoard();
        }

        /// <summary>Points: level, XP bar and facts together; the room a tile keeps for its words, and the Daily card for its lines.</summary>
        const float FootHeight = 67f;
        const float TileWords = 78f;
        const float DailyWords = 163f;

        /// <summary>From this height on the Daily card's title stands over its picture.</summary>
        const float DailyTall = 116f;

        void PlaceScene(CompanyShellLayout.Metrics m)
        {
            var p = m.Point;
            var scale = m.CanvasScale;
            var scene = m.Scene;
            OverlayWidgets.Stretch(_sceneCard);
            OverlayWidgets.PlaceIn(_scene, m.Notice, scene, scale);
            var picture = CompanyShellLayout.Picture(m);
            OverlayWidgets.PlaceIn(_yard.rectTransform, scene, picture, scale);
            OverlayWidgets.PlaceIn(_yardTrucks.rectTransform, scene, Part(picture, CompanyPictures.TrucksPart), scale);

            // Dark under the words, thinning out over the office; where the picture ends it melts into the card.
            var sceneW = scene.width / p;
            var sceneH = scene.height / p;
            var words = (m.Identity.xMax - scene.xMin) / p;
            var from = Mathf.Max(0f, (picture.xMin - scene.xMin) / p);
            In(_sceneLeft.rectTransform, m.Notice, scene, from - 1f, 0f, words - from, sceneH, p, scale);
            In(_sceneWords.rectTransform, m.Notice, scene, from - 1f, 0f, words - 14f - from + 1f, sceneH, p, scale);
            In(_sceneEdge.rectTransform, m.Notice, scene, words - 14f, 0f, 44f, sceneH, p, scale);
            In(_sceneRight.rectTransform, m.Notice, scene, sceneW - 16f, 0f, 14f, sceneH, p, scale);
            // Past the scene's own edges (they lie on the card, not in the scene's window), so no last pixel of the picture shows there.
            In(_sceneEnd.rectTransform, m.Notice, scene, sceneW - 2f, -4f, 8f, sceneH + 8f, p, scale);
            In(_sceneFoot.rectTransform, m.Notice, scene, 0f, sceneH - 17f, sceneW, 16f, p, scale);
            In(_sceneFloor.rectTransform, m.Notice, scene, -4f, sceneH - 1f, sceneW + 8f, 8f, p, scale);
        }

        /// <summary>A part of the whole picture, given in its own pixels, on the screen.</summary>
        static Rect Part(Rect picture, RectInt part)
        {
            var perPixel = picture.width / CompanyPictures.Width;
            return new Rect(picture.xMin + part.x * perPixel, picture.yMin + part.y * perPixel, part.width * perPixel, part.height * perPixel);
        }

        /// <summary>The company's name on the board over the docks: one line in the largest letters the board takes.</summary>
        void PlaceBoard()
        {
            var m = _metrics;
            if (_board == null || m.CanvasScale < 0.0001f || !_board.gameObject.activeSelf)
                return;
            var picture = CompanyShellLayout.Picture(m);
            var share = CompanyPictures.Board;
            var board = new Rect(picture.xMin + share.x * picture.width, picture.yMin + share.y * picture.height, share.width * picture.width, share.height * picture.height);
            OverlayWidgets.PlaceIn(_board.rectTransform, m.Scene, board, m.CanvasScale);
            var width = board.width / m.CanvasScale * 0.92f;
            _board.fontSize = Mathf.Max(1, Mathf.RoundToInt(board.height / m.CanvasScale * 0.72f));
            var need = _board.preferredWidth;
            if (need > width)
                _board.fontSize = Mathf.Max(1, Mathf.FloorToInt(_board.fontSize * width / need));
        }

        const float FounderIcon = 13f;

        /// <summary>
        /// The badges, then the name in the largest letters that show it whole. The badges stand beside "Company" while
        /// they fit there, else in a row of their own under it; without a badge the name moves up.
        /// </summary>
        void PlaceName()
        {
            var m = _metrics;
            if (_demoPlate == null || m.CanvasScale < 0.0001f)
                return;
            const float gap = 6f;
            var unit = m.Unit;
            var idW = m.Identity.width / m.Point;
            var demo = _demoPlate.gameObject.activeSelf;
            var founder = _founderPlate.gameObject.activeSelf;
            var pack = _packPlate.gameObject.activeSelf;
            var demoW = demo ? _demo.preferredWidth / unit + 14f : 0f;
            var founderW = founder ? BadgeWidth(_founder, unit, FounderSign) : 0f;
            var packW = pack ? BadgeWidth(_pack, unit, FounderIcon) : 0f;
            var gaps = gap * Mathf.Max(0, (demo ? 1 : 0) + (founder ? 1 : 0) + (pack ? 1 : 0) - 1);
            var beside = _title.preferredWidth / unit + 10f;
            var row = beside + demoW + founderW + packW + gaps > idW;
            // Too long even for a row: the Founder badge keeps its sign and leaves its word.
            if (row && founder && demoW + founderW + packW + gaps > idW)
                founderW = BadgeTextX(FounderSign) + 1f;
            // In the title row the badges are centred on "Company", above the identity's own top.
            var x = row ? 0f : beside;
            var y = row ? 2f : -CompanyShellLayout.HeaderHeight + (CompanyShellLayout.HeaderHeight - UiMetrics.BadgeHeight) * 0.5f;
            if (founder)
            {
                PlaceBadge(_founderPlate, _founderIcon, _founder, x, y, founderW, FounderSign);
                x += founderW + gap;
            }

            if (pack)
            {
                PlaceBadge(_packPlate, _packIcon, _pack, x, y, packW, FounderIcon);
                x += packW + gap;
            }

            if (demo)
                In(_demoPlate, m.Notice, m.Identity, x, y, demoW, UiMetrics.BadgeHeight, m.Point, m.CanvasScale);

            _name.fontSize = UiType.ScreenTitle.FontSize(unit);
            var smallest = Mathf.RoundToInt(10f * unit);
            // "Change" stands right after the name.
            var change = _rename.gameObject.activeSelf ? _rename.GetComponent<UiButtonFace>().Label.preferredWidth / unit + 2f : 0f;
            var nameW = idW - (change > 0f ? change + 10f : 0f);
            while (_name.fontSize > smallest && _name.preferredWidth / unit > nameW)
                _name.fontSize--;
            // The widest names leave no room beside them: "Change" then stands after the badges, above the name.
            var above = change > 0f && _name.preferredWidth / unit > nameW;
            if (above)
            {
                nameW = idW;
                _name.fontSize = UiType.ScreenTitle.FontSize(unit);
                while (_name.fontSize > smallest && _name.preferredWidth / unit > nameW)
                    _name.fontSize--;
                In((RectTransform)_rename.transform, m.Notice, m.Identity, x, y + (UiMetrics.BadgeHeight - 19f) * 0.5f, change, 19f, m.Point, m.CanvasScale);
            }

            var nameY = row && (demo || founder || pack || above) ? 22f : 2f;
            In(_name.rectTransform, m.Notice, m.Identity, 0f, nameY, nameW, 27f, m.Point, m.CanvasScale);
            if (change > 0f && !above)
                In((RectTransform)_rename.transform, m.Notice, m.Identity, Mathf.Min(_name.preferredWidth / unit + 10f, nameW + 10f), nameY + 5f, change, 19f, m.Point, m.CanvasScale);
        }

        /// <summary>The painted Founder badge is a medal pinned to its plate, a little higher than it.</summary>
        const float FounderMedal = 22f;

        static float FounderSign => UiPictures.Get(UiPictures.FounderBadge) != null ? FounderMedal : FounderIcon;

        static float BadgeSignX(float sign) => sign > UiMetrics.BadgeHeight ? -1f : 5f;

        static float BadgeTextX(float sign) => BadgeSignX(sign) + sign + 4f;

        static float BadgeWidth(Text label, float unit, float sign)
        {
            return BadgeTextX(sign) + label.preferredWidth / unit + 7f;
        }

        void PlaceBadge(RectTransform badge, Image icon, Text label, float x, float y, float w, float sign)
        {
            var m = _metrics;
            In(badge, m.Notice, m.Identity, x, y, w, UiMetrics.BadgeHeight, m.Point, m.CanvasScale);
            var plate = new Rect(0f, 0f, w * m.Point, UiMetrics.BadgeHeight * m.Point);
            In(icon.rectTransform, plate, plate, BadgeSignX(sign), (UiMetrics.BadgeHeight - sign) * 0.5f, sign, sign, m.Point, m.CanvasScale);
            var wordsX = BadgeTextX(sign);
            var words = w > wordsX + 4f;
            label.enabled = words;
            if (words)
                In(label.rectTransform, plate, plate, wordsX, 0f, w - wordsX, UiMetrics.BadgeHeight, m.Point, m.CanvasScale);
        }

        /// <summary>The title row; on a failed read the message over "Try again" on a plate at the picture's upper right, clear of the words.</summary>
        void PlaceHeader()
        {
            var m = _metrics;
            if (_card == null || m.CanvasScale < 0.0001f)
                return;
            var card = m.Notice;
            var header = m.Header;
            var p = m.Point;
            var scale = m.CanvasScale;
            In(_title.rectTransform, card, header, 0f, 0f, header.width / p, header.height / p, p, scale);
            if (_retry == null || !_retry.gameObject.activeSelf)
                return;
            const float inset = 8f;
            const float iconRoom = UiMetrics.IconRow + 6f;
            var unit = m.Unit;
            var scene = m.Scene;
            var face = _retry.GetComponent<UiButtonFace>();
            var retryW = Mathf.Max(110f, face.Label.preferredWidth / unit + 32f);
            var room = (scene.xMax - m.Identity.xMax) / p - 24f;
            var textW = Mathf.Max(retryW - iconRoom, Mathf.Min(_errorText.preferredWidth / unit + 2f, room - inset * 2f - iconRoom));
            var plateW = textW + iconRoom + inset * 2f;
            var lines = _errorText.preferredWidth / unit > textW ? 2 : 1;
            var textH = lines * UiType.Secondary.Line;
            var plateH = inset + textH + 6f + UiMetrics.SecondaryHeight + inset;
            var x = scene.width / p - 12f - plateW;
            const float y = 12f;
            In(_errorPlate.rectTransform, card, scene, x, y, plateW, plateH, p, scale);
            In(_errorIcon.rectTransform, card, scene, x + inset, y + inset + (textH - UiMetrics.IconRow) * 0.5f, UiMetrics.IconRow, UiMetrics.IconRow, p, scale);
            In(_errorText.rectTransform, card, scene, x + inset + iconRoom, y + inset, textW, textH, p, scale);
            In((RectTransform)_retry.transform, card, scene, x + plateW - inset - retryW, y + inset + textH + 6f, retryW, UiMetrics.SecondaryHeight, p, scale);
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
