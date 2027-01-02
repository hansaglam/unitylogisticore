using System;
using System.Collections.Generic;
using System.Globalization;
using LogistiCore.Backend;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// The Daily screen (günlük ödüller), opened from the Company screen's Daily rewards button over the frame
    /// between the shared top bar and the tab bar. Left: the week's seven login rewards as pictures that grow from
    /// one bundle to a full container (<see cref="DailyPictures"/>; today lit, collected days stepped back and
    /// checked), and under them today's reward large with the claim button; once it is collected, tomorrow's stands
    /// there. Right: today's three quests, each with its picture, progress, reward and a claim button, and the time to
    /// the next UTC+3 day. It reads an
    /// <see cref="IDailySource"/>; every number is the source's. A claim sends one intent and is never retried;
    /// while live commands are off it answers LIVE_HOLD and the note says so. There is no ad button (rewarded
    /// ads are hidden in v2.0). Texts are rewritten only when the state, the locale, the layout or the
    /// countdown's second changes.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DailyPanel : MonoBehaviour
    {
        public const string ObjectName = "DailyPanel";

        static readonly Color Scrim = OverlayWidgets.PanelBackdrop;

        /// <summary>A collected day steps back: its plate, its words and its line.</summary>
        static readonly Color Quiet = new Color(MapHudPalette.InkMuted.r, MapHudPalette.InkMuted.g, MapHudPalette.InkMuted.b, 0.75f);
        static readonly Color QuietPlate = new Color(MapHudPalette.CardGlass.r, MapHudPalette.CardGlass.g, MapHudPalette.CardGlass.b, 0.35f);
        static readonly Color Clear = new Color(0f, 0f, 0f, 0f);

        /// <summary>The pool of light a picture stands in: warm behind a reward, cool behind today's day and tomorrow's reward.</summary>
        internal static readonly Color AmberLight = new Color(MapHudPalette.Amber.r, MapHudPalette.Amber.g, MapHudPalette.Amber.b, 0.34f);
        internal static readonly Color CyanLight = new Color(MapHudPalette.Cyan.r, MapHudPalette.Cyan.g, MapHudPalette.Cyan.b, 0.22f);

        /// <summary>A picture that is behind us (collected), and one still to come.</summary>
        static readonly Color Behind = new Color(0.62f, 0.72f, 0.80f, 0.42f);
        internal static readonly Color Waiting = new Color(0.86f, 0.92f, 0.98f, 0.80f);
        static readonly Color GoldBack = new Color(MapHudPalette.Ground.r, MapHudPalette.Ground.g, MapHudPalette.Ground.b, 0.88f);

        sealed class Tile
        {
            public RectTransform Rect;
            public Image Face;
            public Image Edge;
            public Image Light;
            public Image Picture;
            public Text Day;
            public Text Amount;
            public Image Check;
            public Image GoldPlate;
            public RawImage GoldSign;
            public Text Gold;
            public bool Today;
            public bool Claimed;
        }

        sealed class Row
        {
            public RectTransform Rect;
            public Image Face;
            public Image Edge;
            public Image Picture;
            public RectTransform CityWindow;
            public RawImage City;
            public string CityId = string.Empty;
            public Image Go;
            public Button Open;
            public AppTab Tab = AppTab.None;
            public Text Title;
            public Text Reward;
            public Text Progress;
            public RectTransform Bar;
            public RectTransform Fill;
            public Button Action;
            public Image ActionFace;
            public Image ActionEdge;
            public Image Taken;
            public Text ActionLabel;
            public bool CanClaim;
            public string Slot = string.Empty;
        }

        IDailySource _source;
        Image _demoPlate;
        Image _closeBox;
        float _unit = 1f;
        readonly List<KeyValuePair<Image, float>> _rounded = new List<KeyValuePair<Image, float>>(24);
        RectTransform _blocker;
        RectTransform _panel;
        Image _headerIcon;
        Text _title;
        Text _demo;
        Button _close;
        Text _loginTitle;
        Text _streak;
        Button _claim;
        Text _claimLabel;
        Image _today;
        Image _todayEdge;
        RectTransform _todayWindow;
        Image _todayLight;
        Image _todayPicture;
        Text _todayTitle;
        Text _todayNext;
        FacilityEffectsSettings _effects;
        Text _questTitle;
        Text _reset;
        Text _note;
        readonly Tile[] _tiles = new Tile[DailyLayout.Days];
        readonly Row[] _rows = new Row[DailyLayout.Quests];

        DailyLayout.Metrics _metrics;
        bool _built;
        bool _placed;
        bool _open;
        bool _pending;
        bool _dirty = true;
        bool _listening;
        bool _canClaimLogin;

        /// <summary>Today's reward is collected and an ad brings its LGC once more: the same button offers it.</summary>
        bool _adOffered;
        bool _copyMissing;
        long _shownSecond = long.MinValue;
        string _messageKey = string.Empty;
        bool _messageIsError;
        ClientDailyState _shown;
        int _claimLevel;
        bool _claimLogin;
        int _claimPicture;
        int _shownPhase = -1;

        public IDailySource Source => _source;
        public bool IsOpen => _open;
        public bool Pending => _pending;
        public Button CloseButton => _close;
        public Button ClaimButton => _claim;
        public DailyLayout.Metrics Metrics => _metrics;

        /// <summary>The key of the note line: a claim result, an error messageKey, or empty (the idle note).</summary>
        public string MessageKey => _messageKey;

        public string TitleText => Shown(_title);
        public string DemoText => Shown(_demo);
        public string LoginTitleText => Shown(_loginTitle);
        public string StreakText => Shown(_streak);
        public string ClaimText => Shown(_claimLabel);
        public bool ClaimInteractable => _claim != null && _claim.gameObject.activeInHierarchy && _claim.interactable;
        public string QuestTitleText => Shown(_questTitle);
        public string ResetText => Shown(_reset);
        public string NoteText => Shown(_note);

        public int TilesShown => CountTiles();
        public string TileDayText(int i) => i >= 0 && i < _tiles.Length ? Shown(_tiles[i].Day) : string.Empty;
        public string TileAmountText(int i) => i >= 0 && i < _tiles.Length ? Shown(_tiles[i].Amount) : string.Empty;
        public bool TileToday(int i) => i >= 0 && i < _tiles.Length && Visible(_tiles[i].Rect) && _tiles[i].Today;
        public bool TileClaimedMark(int i) => i >= 0 && i < _tiles.Length && Visible(_tiles[i].Rect) && _tiles[i].Check.gameObject.activeSelf;

        public int RowsShown => CountRows();
        public string RowTitleText(int i) => i >= 0 && i < _rows.Length ? Shown(_rows[i].Title) : string.Empty;
        public string RowRewardText(int i) => i >= 0 && i < _rows.Length ? Shown(_rows[i].Reward) : string.Empty;
        public string RowProgressText(int i) => i >= 0 && i < _rows.Length ? Shown(_rows[i].Progress) : string.Empty;
        public string RowActionText(int i) => i >= 0 && i < _rows.Length ? Shown(_rows[i].ActionLabel) : string.Empty;
        public bool RowInteractable(int i) => i >= 0 && i < _rows.Length && Visible(_rows[i].Rect) && _rows[i].Action.interactable;
        public Button RowButton(int i) => i >= 0 && i < _rows.Length ? _rows[i].Action : null;
        internal Text RowTitleLabel(int i) => i >= 0 && i < _rows.Length ? _rows[i].Title : null;
        internal Text RowRewardLabel(int i) => i >= 0 && i < _rows.Length ? _rows[i].Reward : null;

        /// <summary>A quest shows its picture: a drawn one, or its city's banner.</summary>
        internal bool RowPictured(int i) => i >= 0 && i < _rows.Length && (_rows[i].CityWindow.gameObject.activeSelf ? _rows[i].City.texture != null : _rows[i].Picture.sprite != null);

        /// <summary>The large picture and its two lines: today's reward, or tomorrow's once today's is collected.</summary>
        internal Sprite TodayPicture => _todayPicture != null && _todayPicture.gameObject.activeInHierarchy ? _todayPicture.sprite : null;
        internal string TodayTitleText => Shown(_todayTitle);
        internal string TodayNextText => Shown(_todayNext);
        internal Text ClaimLabel => _claimLabel;

        /// <summary>The row's own button while a tap on the quest leads somewhere (road: the map, facility: the Facility); else null.</summary>
        internal Button RowOpenButton(int i) => i >= 0 && i < _rows.Length && _rows[i].Open != null && _rows[i].Open.enabled ? _rows[i].Open : null;

        /// <summary>Opens a tab; tests replace it.</summary>
        internal Action<AppTab> Navigate = AppNavigation.ShowTab;
        public float RowFillAmount(int i) => i >= 0 && i < _rows.Length ? _rows[i].Fill.anchorMax.x : 0f;

        /// <summary>Every text the screen draws, for the minimum-size and no-key checks.</summary>
        public Text[] Texts => GetComponentsInChildren<Text>(true);

        internal RectTransform PanelRect => _panel;

        /// <summary>The panel's mark, for the guide that stands on this screen.</summary>
        internal MapPanelCover Cover => _panel != null ? _panel.GetComponent<MapPanelCover>() : null;


        /// <summary>True while some line still waits for its table (written again on the next refresh).</summary>
        internal bool CopyPending => _dirty;
        internal RectTransform TileRect(int i) => i >= 0 && i < _tiles.Length ? _tiles[i].Rect : null;
        internal RectTransform RowRect(int i) => i >= 0 && i < _rows.Length ? _rows[i].Rect : null;
        internal RectTransform RowButtonRect(int i) => i >= 0 && i < _rows.Length ? (RectTransform)_rows[i].Action.transform : null;
        internal RectTransform ClaimRect => _claim != null ? (RectTransform)_claim.transform : null;

        public static DailyPanel Attach(RectTransform root, Font font)
        {
            if (root == null)
                return null;

            var existing = root.GetComponentInChildren<DailyPanel>(true);
            if (existing != null)
                return existing;

            var item = new GameObject(ObjectName, typeof(RectTransform));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(root, false);
            var rect = (RectTransform)item.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var panel = item.AddComponent<DailyPanel>();
            panel.Build(font);
            return panel;
        }

        public void Bind(IDailySource source)
        {
            _source = source;
            _pending = false;
            _messageKey = string.Empty;
            _shown = null;
            _dirty = true;
            Refresh();
        }

        public DailyDemoSource BindDemo()
        {
            var demo = new DailyDemoSource(Time.realtimeSinceStartup);
            Bind(demo);
            return demo;
        }

        public bool Open()
        {
            if (_open || _source == null)
                return false;

            _open = true;
            _dirty = true;
            transform.SetAsLastSibling();
            AppAnalytics.Events.DailyOpen(
                _source.IsDemo,
                _source.TryGetState(out var state) && state != null && state.Login.Rewards != null ? state.Login.StreakDay : -1);
            _source.Refresh();
            ApplyVisibility();
            Refresh();
            return true;
        }

        public bool Close()
        {
            if (!_open)
                return false;

            _open = false;
            if (!_pending)
                _messageKey = string.Empty;
            ApplyVisibility();
            return true;
        }

        /// <summary>Sends one claim for today's login reward; false when it cannot be sent. Never retried.</summary>
        public bool ClaimLogin()
        {
            if (!CanSend() || !_canClaimLogin)
                return false;

            Sending(true);
            _source.ClaimLogin(OnResult);
            return true;
        }

        /// <summary>The button under today's reward: collects it, and once it is collected watches the ad that brings it again.</summary>
        public bool TapLogin()
        {
            if (!_adOffered || _canClaimLogin)
                return ClaimLogin();
            if (!CanSend())
                return false;
            _messageKey = string.Empty;
            return AdRewards.Start(ClientAdPlacements.LoginDouble);
        }

        void OnAds()
        {
            _dirty = true;
        }

        void OnAdPaid(ClientAdReceipt receipt)
        {
            if (this == null || !_open || receipt.Placement != ClientAdPlacements.LoginDouble)
                return;
            UiSoundPlayer.Play(this, UiSoundCue.DailyClaim);
            UiSoundPlayer.Pulse(this, UiHapticMoment.Claim);
            var overlay = RewardOverlay.Attach(transform.parent as RectTransform);
            if (overlay != null)
            {
                var picture = _shown != null ? Mathf.Clamp(_shown.Login.TodayDay, 1, DailyLayout.Days) - 1 : 0;
                overlay.ShowAll(new List<RewardMoment>(1) { RewardMoment.Reward(RewardSource.DailyLogin, receipt.AmountMinor, receipt.Currency, receipt.Scale, 0, picture: picture) });
            }
        }

        /// <summary>Sends one claim for a completed quest row; false when it cannot be sent. Never retried.</summary>
        public bool ClaimQuest(int index)
        {
            if (!CanSend() || index < 0 || index >= _rows.Length)
                return false;

            var row = _rows[index];
            if (!Visible(row.Rect) || !row.CanClaim || row.Slot.Length == 0)
                return false;

            Sending(false);
            _source.ClaimQuest(row.Slot, OnResult);
            return true;
        }

        /// <summary>A tap on a road or facility quest: closes the screen and opens the map or the Facility. Sends nothing.</summary>
        public bool OpenQuest(int index)
        {
            if (!_open || index < 0 || index >= _rows.Length || !Visible(_rows[index].Rect) || _rows[index].Tab == AppTab.None)
                return false;

            Close();
            Navigate(_rows[index].Tab);
            return true;
        }

        void SetTab(int index, AppTab tab)
        {
            var row = _rows[index];
            row.Tab = tab;
            var opens = tab != AppTab.None;
            if (opens && row.Open == null)
            {
                row.Open = row.Rect.gameObject.AddComponent<Button>();
                row.Open.targetGraphic = row.Face;
                row.Open.onClick.AddListener(() => OpenQuest(index));
            }

            if (row.Open != null)
                row.Open.enabled = opens;
            row.Face.raycastTarget = opens;
            SetActive(row.Go.gameObject, opens);
        }

        bool CanSend()
        {
            return _open && !_pending && _source != null && _shown != null && _shown.DailyReady;
        }

        void Sending(bool login)
        {
            // The level getMyDailyState reported before the claim: a level-up is shown only when the
            // claim result's level is above it.
            _claimLevel = _shown != null ? _shown.Level : 0;
            _claimLogin = login;
            _claimPicture = login && _shown != null ? Mathf.Clamp(_shown.Login.TodayDay, 1, DailyLayout.Days) - 1 : DailyPictures.QuestReward;
            _pending = true;
            _messageKey = OpsContent.DailyBusy;
            _messageIsError = false;
            _dirty = true;
            Refresh();
        }

        void OnResult(DailyClaimResult result)
        {
            _pending = false;
            _messageKey = result.MessageKey;
            _messageIsError = !result.Ok && result.ErrorCode != "LIVE_HOLD";
            _shown = null;
            _dirty = true;
            if (this != null)
            {
                Refresh();
                if (result.Ok && result.HasReward)
                {
                    UiSoundPlayer.Play(this, UiSoundCue.DailyClaim);
                    UiSoundPlayer.Pulse(this, UiHapticMoment.Claim);
                    ShowReward(result.Reward);
                }
                else if (_messageIsError)
                {
                    UiSoundPlayer.Play(this, UiSoundCue.Error);
                }
            }
        }

        /// <summary>The claim's reward popup (and a level-up when the result's level rose), over this screen.</summary>
        void ShowReward(ClientClaimReward reward)
        {
            var moments = new List<RewardMoment>(2);
            if (RewardMoments.FromDailyClaim(reward, _claimLogin, _claimLevel, moments, _claimPicture) == 0)
                return;

            var overlay = RewardOverlay.Attach(transform.parent as RectTransform);
            if (overlay != null)
                overlay.ShowAll(moments);
        }

        void Awake()
        {
            Build(ShellWidgets.Builtin());
        }

        void OnEnable()
        {
            if (!_listening)
            {
                LocalizationSettings.SelectedLocaleChanged += OnLocale;
                AdRewards.Changed += OnAds;
                AdRewards.Paid += OnAdPaid;
                _listening = true;
            }

            _dirty = true;
        }

        void OnDisable()
        {
            if (_listening)
            {
                LocalizationSettings.SelectedLocaleChanged -= OnLocale;
                AdRewards.Changed -= OnAds;
                AdRewards.Paid -= OnAdPaid;
                _listening = false;
            }
        }

        void OnLocale(Locale locale)
        {
            _dirty = true;
            if (this != null && isActiveAndEnabled)
                Refresh();
        }

        void LateUpdate()
        {
            if (!Application.isPlaying)
                return;

            Refresh();
            Breathe();
        }

        /// <summary>
        /// The light behind a reward that waits swells and sinks slowly. Only the renderer's alpha moves, so nothing is
        /// laid out or drawn again; Effects quality Low keeps it still.
        /// </summary>
        void Breathe()
        {
            if (!_open || _todayLight == null || !_todayLight.gameObject.activeInHierarchy)
                return;
            var still = !_canClaimLogin || !UiFeel.Celebration(UiFeel.Read(ref _effects));
            _todayLight.canvasRenderer.SetAlpha(still ? 1f : 0.80f + 0.20f * Mathf.Sin(Time.unscaledTime * 2.2f));
        }

        public void Apply(float screenWidth, float screenHeight, Rect safeArea)
        {
            Build(ShellWidgets.Builtin());
            _metrics = DailyLayout.Evaluate(screenWidth, screenHeight, safeArea);
            _placed = true;
            _dirty = true;
            Refresh();
        }

        public void Refresh()
        {
            if (!_built)
                return;

            ApplyVisibility();
            if (!_open)
                return;

            var state = default(ClientDailyState);
            var has = _source != null && _source.TryGetState(out state) && state != null;
            if (!has)
                state = null;
            var second = Second();
            // Without a state the screen says loading or failed: a change between the two is a change too.
            var phase = state != null ? 0 : _source != null && _source.Failed ? 2 : 1;
            if (!_dirty && ReferenceEquals(state, _shown) && phase == _shownPhase)
            {
                if (second != _shownSecond)
                    PresentReset(second);
                return;
            }

            if (Present(state))
            {
                _dirty = false;
                _shown = state;
                _shownPhase = phase;
            }

            PresentReset(second);
        }

        long Second()
        {
            if (_source == null)
                return -1;
            var seconds = _source.ResetSeconds(Application.isPlaying ? Time.realtimeSinceStartup : 0f);
            return seconds < 0d ? -1 : (long)Math.Ceiling(seconds);
        }

        void ApplyVisibility()
        {
            if (!_built)
                return;

            if (_panel.gameObject.activeSelf != _open)
                _panel.gameObject.SetActive(_open);
            if (_blocker.gameObject.activeSelf != _open)
                _blocker.gameObject.SetActive(_open);
        }

        /// <summary>Writes every line. False while the tables are not loaded yet (tried again next frame).</summary>
        bool Present(ClientDailyState state)
        {
            var culture = LocaleService.CurrentCulture;
            var title = Lookup(OpsContent.DailyTitle);
            _title.text = title;
            var demo = _source != null && _source.IsDemo;
            _demo.text = demo ? Lookup(OpsContent.FacilityDemo) : string.Empty;
            _demo.gameObject.SetActive(demo && _demo.text.Length > 0);
            SetActive(_demoPlate.gameObject, _demo.gameObject.activeSelf);
            _loginTitle.text = Lookup(OpsContent.DailyLoginTitle);
            _questTitle.text = Lookup(OpsContent.DailyQuestsTitle);

            var ready = state != null && state.DailyReady;
            SetActive(_streak.gameObject, ready);
            SetActive(_claim.gameObject, ready);
            SetActive(_today.gameObject, ready);
            SetActive(_todayTitle.gameObject, ready);
            SetActive(_todayNext.gameObject, ready);
            for (var i = 0; i < _tiles.Length; i++)
                SetActive(_tiles[i].Rect.gameObject, ready);
            for (var i = 0; i < _rows.Length; i++)
            {
                if (!ready)
                    HideRow(_rows[i]);
            }

            if (!ready)
            {
                _canClaimLogin = false;
                _note.text = Lookup(state != null
                    ? OpsContent.DailyUnavailable
                    : _source != null && _source.Failed
                        ? OpsContent.ReadErrorKey(_source is DailyLiveSource live && live.RateLimited, OpsContent.DailyLoadError)
                        : OpsContent.DailyLoading);
                _note.color = MapHudPalette.InkMuted;
                Layout();
                return title.Length > 0;
            }

            _copyMissing = false;
            var login = state.Login;
            _streak.text = login.StreakDay > 0
                ? Format(
                    Lookup(OpsContent.DailyLoginStreak),
                    login.StreakDay.ToString("N0", culture),
                    // The cycle length is the backend's reward list, not a number in the copy.
                    (login.Rewards != null && login.Rewards.Length > 0 ? login.Rewards.Length : DailyLayout.Days).ToString("N0", culture))
                : Lookup(OpsContent.DailyLoginStreakNone);

            var dayTemplate = Lookup(OpsContent.DailyLoginDay);
            var today = Lookup(OpsContent.DailyLoginToday);
            for (var i = 0; i < _tiles.Length; i++)
            {
                var tile = _tiles[i];
                var day = i + 1;
                var reward = i < login.Rewards.Length ? login.Rewards[i].RewardMinor : string.Empty;
                tile.Today = day == login.TodayDay;
                tile.Claimed = login.DayClaimed(day);
                tile.Day.text = tile.Today && today.Length > 0 ? today : Format(dayTemplate, day.ToString("N0", culture));
                tile.Amount.text = DailyCopy.WholeAmount(reward, state.Scale, culture);
                SetActive(tile.Check.gameObject, tile.Claimed);
                var last = day == DailyLayout.Days;
                // A day with Gold says how much on its picture.
                var gold = !tile.Claimed && i < login.Rewards.Length ? login.Rewards[i].Gold : 0;
                tile.Gold.text = gold > 0 ? "+" + gold.ToString("N0", culture) : string.Empty;
                SetActive(tile.GoldPlate.gameObject, gold > 0);
                var open = tile.Today && !tile.Claimed;
                SetActive(tile.Light.gameObject, open || last && !tile.Claimed);
                tile.Light.color = open ? CyanLight : AmberLight;
                tile.Picture.color = tile.Claimed ? Behind : Color.white;
                tile.Face.color = open ? MapHudPalette.CyanFill : tile.Claimed ? QuietPlate : MapHudPalette.CardGlass;
                tile.Edge.color = open ? MapHudPalette.Cyan : tile.Claimed ? Clear : last ? MapHudPalette.CyanLine : MapHudPalette.LineQuiet;
                tile.Day.color = open ? MapHudPalette.Ink : tile.Claimed ? Quiet : MapHudPalette.InkSecondary;
                tile.Amount.color = tile.Claimed ? Quiet : open || last ? MapHudPalette.Amber : MapHudPalette.InkSecondary;
            }

            _canClaimLogin = login.ClaimableToday;
            var claimText = _canClaimLogin
                ? Format(Lookup(OpsContent.DailyLoginClaim), Money(login.TodayRewardMinor, state, culture) + (login.TodayGold > 0 ? " + " + MapPackCopy.Gold(login.TodayGold) : string.Empty))
                : Lookup(OpsContent.DailyLoginClaimed);
            PresentToday(state, culture);
            var adBusy = !_canClaimLogin && AdRewards.BusyWith(ClientAdPlacements.LoginDouble);
            var ad = default(AdOffer);
            _adOffered = !_canClaimLogin && !demo && AdRewards.TryOffer(ClientAdPlacements.LoginDouble, out ad);
            if (_adOffered)
                claimText = Format(Lookup(ad.Watched ? OpsContent.AdTake : OpsContent.AdWatch), Money(ad.AmountMinor, state, culture));
            var claimFace = _claim.GetComponent<UiButtonFace>();
            if (adBusy)
            {
                claimFace.Load(Lookup(AdRewards.BusyKey));
            }
            else
            {
                if ((_canClaimLogin || _adOffered) && !_pending)
                    claimFace.Enable();
                else
                    claimFace.Disable(null);
                // After the face: leaving "loading" brings the words from before it back.
                _claimLabel.text = claimText;
            }

            var claim = Lookup(OpsContent.DailyClaim);
            var claimed = Lookup(OpsContent.DailyClaimed);
            var running = Lookup(OpsContent.DailyInProgress);
            var progressTemplate = Lookup(OpsContent.DailyProgress);
            var xpTemplate = Lookup(OpsContent.DailyRewardXp);
            for (var i = 0; i < _rows.Length; i++)
            {
                var row = _rows[i];
                if (i >= state.Quests.Length)
                {
                    HideRow(row);
                    continue;
                }

                var quest = state.Quests[i];
                SetActive(row.Rect.gameObject, true);
                row.Slot = quest.Slot;
                PresentPicture(row, quest);
                SetTab(i, DailyCopy.QuestTab(quest));
                row.Title.text = Join(Lookup(DailyCopy.DifficultyKey(quest.Slot)), QuestTitle(quest, culture));
                row.Progress.text = Format(progressTemplate, quest.Progress.ToString("N0", culture), quest.Target.ToString("N0", culture));
                var xp = quest.RewardXp > 0 ? Format(xpTemplate, quest.RewardXp.ToString("N0", culture)) : string.Empty;
                row.Reward.text = JoinWide(Money(quest.RewardMinor, state, culture), xp);
                row.Fill.anchorMax = new Vector2(DailyCopy.Fill(quest), 1f);
                // A reward that waits stands out; one that was taken steps back.
                var waits = quest.Claimable;
                row.Face.color = quest.Claimed ? QuietPlate : MapHudPalette.CardGlass;
                row.Edge.color = waits ? MapHudPalette.CyanLine : quest.Claimed ? Clear : MapHudPalette.LineQuiet;
                row.Fill.GetComponent<Image>().color = quest.Claimed ? Quiet : MapHudPalette.Cyan;
                row.Picture.color = quest.Claimed ? Behind : Color.white;
                row.City.color = row.Picture.color;
                row.Title.color = quest.Claimed ? MapHudPalette.InkMuted : MapHudPalette.Ink;
                row.Progress.color = quest.Claimed ? Quiet : waits ? MapHudPalette.Cyan : MapHudPalette.InkSecondary;
                row.Reward.color = quest.Claimed ? Quiet : MapHudPalette.Amber;
                SetActive(row.Taken.gameObject, quest.Claimed);
                row.CanClaim = quest.Claimable;
                row.ActionLabel.text = quest.Claimed ? claimed : quest.Claimable ? claim : running;
                SetAction(row, quest.Claimable, quest.Claimable && !_pending);
            }

            var adMessage = _canClaimLogin || adBusy ? string.Empty : AdRewards.MessageFor(ClientAdPlacements.LoginDouble);
            if (adMessage.Length > 0)
            {
                _note.text = Lookup(adMessage);
            }
            else if (_messageKey.Length > 0)
            {
                _note.text = Lookup(_messageKey);
                if (_note.text.Length == 0)
                    _note.text = Lookup(OpsContent.BuildError);
            }
            else
            {
                // Live commands stay off in v2.0 until the owner opens them: say so up front.
                _note.text = ClientCommandAuthorization.AllowsDispatch(ClientDailyCallables.ClaimLoginReward, ClientJobsRuntime.Settings, FirebaseClient.Current, FirebaseClient.SdkAppReady)
                    ? string.Empty
                    : Lookup(OpsContent.ErrorLiveHold);
            }

            var warns = adMessage.Length > 0 ? adMessage != OpsContent.AdLate : _messageIsError && _messageKey.Length > 0;
            _note.color = warns ? MapHudPalette.Warn : MapHudPalette.InkMuted;
            Layout();
            return title.Length > 0 && _streak.text.Length > 0 && claim.Length > 0 && !_copyMissing;
        }

        /// <summary>The large card: today's reward until it is collected, then what tomorrow brings.</summary>
        void PresentToday(ClientDailyState state, CultureInfo culture)
        {
            var login = state.Login;
            var next = DailyCopy.Next(login);
            var tomorrow = DailyCopy.Tomorrow(state, culture);
            _todayPicture.sprite = DailyPictures.Day(_canClaimLogin || next < 0 ? login.TodayDay : next + 1);
            _todayPicture.enabled = _todayPicture.sprite != null;
            _todayPicture.color = _canClaimLogin ? Color.white : Waiting;
            _todayLight.color = _canClaimLogin ? AmberLight : CyanLight;
            _todayEdge.color = _canClaimLogin ? MapHudPalette.CyanLine : MapHudPalette.LineQuiet;
            _todayTitle.text = _canClaimLogin ? Format(Lookup(OpsContent.DailyLoginDay), login.TodayDay.ToString("N0", culture)) : tomorrow;
            _todayNext.text = _canClaimLogin ? tomorrow : string.Empty;
        }

        /// <summary>A city quest shows that city; the others what they ask for.</summary>
        void PresentPicture(Row row, ClientDailyQuest quest)
        {
            var banner = quest.Type == ClientDailyQuestTypes.City ? MapCityBanners.Get(quest.CityId) : null;
            SetActive(row.CityWindow.gameObject, banner != null);
            SetActive(row.Picture.gameObject, banner == null);
            if (banner != null)
            {
                row.City.texture = banner;
                row.City.uvRect = MapPackWidgets.CityPart(quest.CityId, banner, 1f);
                return;
            }

            row.Picture.sprite = DailyPictures.Quest(quest);
            row.Picture.enabled = row.Picture.sprite != null;
        }

        void PresentReset(long second)
        {
            _shownSecond = second;
            if (_reset == null)
                return;
            if (second < 0 || _shown == null || !_shown.DailyReady)
            {
                _reset.text = string.Empty;
                return;
            }

            var culture = LocaleService.CurrentCulture;
            var left = TimeSpan.FromSeconds(second);
            // Whole minutes are enough here; the last minute shows seconds.
            if (left.TotalMinutes >= 1d)
                left = TimeSpan.FromMinutes(Math.Ceiling(left.TotalMinutes));
            _reset.text = Format(Lookup(OpsContent.DailyReset), LocalizedFormatting.Duration(left, culture));
        }

        string QuestTitle(ClientDailyQuest quest, CultureInfo culture)
        {
            var key = DailyCopy.QuestTitleKey(quest);
            var template = Lookup(key);
            if (key == OpsContent.DailyQuestDeliveryLong)
                // The number and its unit stay on one line.
                return Format(template.Replace("{0} km", "{0}\u00A0km"), quest.MinDistanceKm.ToString("N0", culture));
            if (key == OpsContent.DailyQuestCity)
            {
                var cityKey = Facility.FacilityHudAdapter.CityKey(quest.CityId);
                var city = cityKey.Length > 0 ? FacilityHud.Lookup(MapContent.Table, cityKey) : string.Empty;
                // The Map table may still be loading: show the dash now and write the line again next frame.
                if (cityKey.Length > 0 && city.Length == 0)
                    _copyMissing = true;
                return Format(template, city.Length > 0 ? city : LocalizedFormatting.Missing);
            }

            return template;
        }

        static string Money(string minor, ClientDailyState state, CultureInfo culture)
        {
            return MapDeliveryResult.MoneyText(minor, state.Currency, state.Scale, culture);
        }

        static string Join(string a, string b)
        {
            if (string.IsNullOrEmpty(a))
                return b ?? string.Empty;
            if (string.IsNullOrEmpty(b))
                return a;
            return a + " · " + b;
        }

        /// <summary>As <see cref="Join"/>, with wider gaps: in the small reward line a single space nearly closes.</summary>
        static string JoinWide(string a, string b)
        {
            return string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b) ? Join(a, b) : a + "  ·  " + b;
        }

        static string Format(string template, string first, string second = "")
        {
            return FacilityHud.Format(template, first, second);
        }

        static string Lookup(string key)
        {
            return FacilityHud.Lookup(OpsContent.Table, key);
        }

        // ---- Layout ----

        void Layout()
        {
            if (!_placed || !_built)
                return;

            var m = _metrics;
            Refit(m.Canvas(1f));
            Place(_blocker, m.Frame);
            Place(_panel, m.Panel);
            var titleFont = m.CanvasFont(DailyLayout.TitlePoints);
            var sectionFont = m.CanvasFont(DailyLayout.SectionTextPoints);
            var bodyFont = m.CanvasFont(DailyLayout.BodyPoints);
            var captionFont = m.CanvasFont(DailyLayout.CaptionPoints);
            var buttonFont = m.CanvasFont(DailyLayout.ButtonPoints);
            var smallFont = m.CanvasFont(DailyLayout.MinReadablePoints);
            var pad = m.Canvas(DailyLayout.PadPoints);

            // Header.
            var header = Local(m.Header);
            var headerIcon = m.Canvas(24f);
            PlaceLocal((RectTransform)_headerIcon.transform, new Rect(header.x + pad, header.y + (header.height - headerIcon) * 0.5f, headerIcon, headerIcon));
            var close = Local(m.Close);
            PlaceLocal((RectTransform)_close.transform, close);
            var closeIcon = ((RectTransform)_close.transform).Find("Icon") as RectTransform;
            if (closeIcon != null)
            {
                closeIcon.anchorMin = closeIcon.anchorMax = closeIcon.pivot = new Vector2(0.5f, 0.5f);
                closeIcon.sizeDelta = new Vector2(m.Canvas(UiMetrics.IconNav), m.Canvas(UiMetrics.IconNav));
                closeIcon.anchoredPosition = Vector2.zero;
                var box = _closeBox.rectTransform;
                box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0.5f);
                box.sizeDelta = new Vector2(m.Canvas(UiMetrics.IconButtonBox), m.Canvas(UiMetrics.IconButtonBox));
                box.anchoredPosition = Vector2.zero;
            }

            var demoW = m.Canvas(48f);
            var titleX = header.x + pad + headerIcon + pad * 0.6f;
            var note = Local(m.Note);
            PlaceLocal(_title.rectTransform, new Rect(titleX, header.y, Mathf.Max(1f, (_note.text.Length > 0 ? note.x : close.x - demoW) - pad - titleX), header.height));
            PlaceLocal(_note.rectTransform, note);
            MapTextFit.Words(_note, _note.text, captionFont, smallFont);
            _note.verticalOverflow = VerticalWrapMode.Overflow;
            var badgeH = m.Canvas(UiMetrics.BadgeHeight);
            var badge = new Rect(close.x - demoW - pad * 0.5f, header.y + (header.height - badgeH) * 0.5f, demoW, badgeH);
            PlaceLocal(_demoPlate.rectTransform, badge);
            PlaceLocal(_demo.rectTransform, badge);
            _title.fontSize = titleFont;
            _demo.fontSize = captionFont;
            Clip(_title);

            // Login strip.
            PlaceLocal(_loginTitle.rectTransform, Local(m.LoginTitle));
            _loginTitle.fontSize = sectionFont;
            Clip(_loginTitle);
            PlaceLocal(_streak.rectTransform, Local(m.Streak));
            _streak.fontSize = captionFont;
            Clip(_streak);
            for (var i = 0; i < _tiles.Length; i++)
            {
                var tile = _tiles[i];
                var local = Local(m.Tile(i));
                PlaceLocal(tile.Rect, local);
                var edge = m.Canvas(3f);
                var line = m.Canvas(DailyLayout.CaptionPoints * 1.2f);
                PlaceTop(tile.Day.rectTransform, 2f, edge, line);
                PlaceTop(tile.Amount.rectTransform, 2f, local.height - edge - line, line);
                tile.Day.fontSize = captionFont;
                Clip(tile.Day);
                MapTextFit.Line(tile.Amount, tile.Amount.text, m.CanvasFont(i == DailyLayout.Days - 1 ? DailyLayout.ButtonPoints : DailyLayout.BodyPoints), captionFont);
                tile.Amount.verticalOverflow = VerticalWrapMode.Overflow;
                // The picture takes all the room between the two lines.
                var room = local.height - (edge + line) * 2f;
                var size = Mathf.Min(room + edge, local.width);
                Foot(tile.Picture.rectTransform, size, edge + line + (room - size) * 0.5f);
                var light = Mathf.Min(local.width, local.height);
                Foot(tile.Light.rectTransform, light, (local.height - light) * 0.5f);
                var check = Mathf.Min(m.Canvas(18f), size * 0.6f);
                Foot(tile.Check.rectTransform, check, edge + line + (room - check) * 0.5f);
                tile.Gold.fontSize = captionFont;
                var sign = m.Canvas(12f);
                var goldText = tile.Gold.text.Length > 0 ? tile.Gold.preferredWidth + 1f : 1f;
                var goldH = m.Canvas(14f);
                Foot(tile.GoldPlate.rectTransform, goldH, edge + line - m.Canvas(1f));
                tile.GoldPlate.rectTransform.sizeDelta = new Vector2(goldText + sign + m.Canvas(8f), goldH);
                PlaceLocal(tile.GoldSign.rectTransform, new Rect(m.Canvas(3f), (goldH - sign) * 0.5f, sign, sign));
                PlaceLocal(tile.Gold.rectTransform, new Rect(m.Canvas(5f) + sign, 0f, goldText, goldH));
            }

            // Today's reward, large.
            var today = Local(m.Today);
            var picture = Local(m.TodayPicture);
            PlaceLocal(_today.rectTransform, today);
            PlaceLocal(_todayWindow, new Rect(0f, 0f, today.width, today.height));
            var pool = today.height * 2.3f;
            PlaceLocal(_todayLight.rectTransform, new Rect(picture.center.x - today.x - pool * 0.5f, (today.height - pool) * 0.5f, pool, pool));
            PlaceLocal(_todayPicture.rectTransform, new Rect(picture.x - today.x, picture.y - today.y, picture.width, picture.height));
            var words = Local(m.TodayTitle);
            var under = Local(m.TodayNext);
            // Alone, the line takes both places.
            PlaceLocal(_todayTitle.rectTransform, _todayNext.text.Length > 0 ? words : new Rect(under.x, under.y, words.width, words.yMax - under.y));
            PlaceLocal(_todayNext.rectTransform, under);
            MapTextFit.Line(_todayTitle, _todayTitle.text, titleFont, smallFont);
            MapTextFit.Line(_todayNext, _todayNext.text, captionFont, smallFont);
            _todayTitle.verticalOverflow = VerticalWrapMode.Overflow;
            _todayNext.verticalOverflow = VerticalWrapMode.Overflow;

            PlaceLocal((RectTransform)_claim.transform, Local(m.Claim));
            UiButtons.FillHeight(_claim);
            // The words keep clear of the button's ends: a long line steps down a little.
            Inset(_claimLabel.rectTransform, m.Canvas(6f), m.Canvas(6f), _claimLabel.rectTransform.offsetMin.y, _claimLabel.rectTransform.offsetMax.y);
            MapTextFit.Line(_claimLabel, _claimLabel.text, buttonFont, smallFont);
            _claimLabel.verticalOverflow = VerticalWrapMode.Overflow;
            _claim.GetComponent<UiButtonFace>().Settle();

            // Quests.
            _streak.alignment = TextAnchor.MiddleRight;
            var questTitle = Local(m.QuestTitle);
            PlaceLocal(_questTitle.rectTransform, new Rect(questTitle.x, questTitle.y, questTitle.width * 0.5f, questTitle.height));
            PlaceLocal(_reset.rectTransform, new Rect(questTitle.x + questTitle.width * 0.5f, questTitle.y, questTitle.width * 0.5f, questTitle.height));
            _questTitle.fontSize = sectionFont;
            _reset.fontSize = captionFont;
            Clip(_questTitle);
            Clip(_reset);
            for (var i = 0; i < _rows.Length; i++)
                LayoutRow(_rows[i], Local(m.Row(i)), Local(m.RowButton(i)), Local(m.RowPicture(i)), pad, bodyFont, captionFont);
        }

        void LayoutRow(Row row, Rect local, Rect button, Rect picture, float pad, int bodyFont, int captionFont)
        {
            PlaceLocal(row.Rect, local);
            var buttonRect = (RectTransform)row.Action.transform;
            PlaceLocal(buttonRect, new Rect(button.x - local.x, button.y - local.y, button.width, button.height));
            var taken = row.Taken.gameObject.activeSelf ? _metrics.Canvas(UiMetrics.IconRow) : 0f;
            Inset(row.ActionLabel.rectTransform, pad * 0.3f + taken, pad * 0.3f);
            PlaceLocal(row.Taken.rectTransform, new Rect(pad * 0.4f, (button.height - _metrics.Canvas(UiMetrics.IconRow)) * 0.5f, _metrics.Canvas(UiMetrics.IconRow), _metrics.Canvas(UiMetrics.IconRow)));
            row.ActionLabel.fontSize = row.CanClaim ? _metrics.CanvasFont(DailyLayout.ButtonPoints) : captionFont;
            // "In progress" on a 16:9 phone's narrower button: two whole lines rather than "…".
            var twoLines = row.ActionLabel.text.IndexOf(' ') > 0 && row.ActionLabel.preferredWidth > row.ActionLabel.rectTransform.rect.width;
            row.ActionLabel.horizontalOverflow = twoLines ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            // One long word ("Abholen") on that button steps down instead of losing its end.
            if (!twoLines)
                MapTextFit.Line(row.ActionLabel, row.ActionLabel.text, row.ActionLabel.fontSize, _metrics.CanvasFont(11f));

            PlaceLocal(row.Picture.rectTransform, new Rect(picture.x - local.x, picture.y - local.y, picture.width, picture.height));
            var window = _metrics.Canvas(3f);
            PlaceLocal(row.CityWindow, new Rect(picture.x - local.x + window, picture.y - local.y + window, picture.width - window * 2f, picture.height - window * 2f));

            var left = picture.xMax - local.x + pad * 0.6f;
            var right = local.width - (button.x - local.x) + pad * 0.4f;
            var width = Mathf.Max(1f, local.width - left - right);
            // The words (one line or two), the bar and the reward stand together in the middle of the row.
            var barH = _metrics.Canvas(5f);
            var barRoom = _metrics.Canvas(9f);
            var rewardH = _metrics.Canvas(DailyLayout.CaptionPoints * 1.2f);
            var titleRoom = local.height - barRoom - rewardH;
            PlaceLine(row.Title.rectTransform, left, right, 0f, titleRoom);
            var least = _metrics.CanvasFont(DailyLayout.MinReadablePoints);
            var words = row.Title.text;
            var titleH = MapTextFit.Words(row.Title, words, bodyFont, least);
            if (titleH > titleRoom && least < bodyFont)
                titleH = MapTextFit.Words(row.Title, words, least, least);
            // The line's own height counts air above and below the letters; two lines may stand a little closer.
            titleH = Mathf.Min(titleH, titleRoom);
            row.Title.verticalOverflow = VerticalWrapMode.Overflow;
            var first = (local.height - titleH - barRoom - rewardH) * 0.5f;
            PlaceLine(row.Title.rectTransform, left, right, first, titleH);
            PlaceLine(row.Bar, left, right, first + titleH + (barRoom - barH) * 0.5f, barH);

            // Under the bar: the reward, and at the right the count (with the arrow of a quest that leads somewhere).
            var bottom = first + titleH + barRoom;
            var go = row.Go.gameObject.activeSelf ? _metrics.Canvas(DailyLayout.QuestGoPoints) : 0f;
            PlaceLocal(row.Go.rectTransform, new Rect(local.width - right - go, local.height - bottom - rewardH + (rewardH - go) * 0.5f, go, go));
            row.Progress.fontSize = captionFont;
            var count = Mathf.Min(row.Progress.preferredWidth + 1f, width * 0.4f);
            PlaceLine(row.Progress.rectTransform, local.width - right - go - count, right + go, bottom, rewardH);
            PlaceLine(row.Reward.rectTransform, left, right + go + count + pad * 0.3f, bottom, rewardH);
            MapTextFit.Line(row.Reward, row.Reward.text, captionFont, least);
            row.Reward.verticalOverflow = VerticalWrapMode.Overflow;
        }

        // ---- Build ----

        void Build(Font font)
        {
            if (_built)
                return;

            _built = true;
            var root = (RectTransform)transform;

            // Under the screen: the frame takes touches so nothing behind reacts.
            _blocker = Fill(root, "DailyBlocker", Scrim, true).rectTransform;
            _panel = UiGlass.Panel(root, "DailyScreen", 1f, out var glass);
            glass.color = OverlayWidgets.OpaqueCard;
            MapPanelCover.Mark(_panel);
            _headerIcon = Icon(_panel, "HeaderIcon", UiIcons.Daily, MapHudPalette.Cyan);
            _title = Line(_panel, "Title", FontStyle.Bold, MapHudPalette.Ink);
            _demoPlate = Round(_panel, "DemoPlate", MapHudPalette.Well, UiMetrics.RadiusBadge, false);
            _demo = Line(_panel, "Demo", FontStyle.Normal, MapHudPalette.InkSecondary);
            _demo.alignment = TextAnchor.MiddleCenter;
            _close = MakeButton(_panel, "Close", Clear, out var closeLabel);
            closeLabel.gameObject.SetActive(false);
            _closeBox = Round(_close.transform, "Box", MapHudPalette.CardGlass, UiMetrics.RadiusIconButton, false);
            Edge(_closeBox, MapHudPalette.Line, UiMetrics.RadiusIconButton);
            Icon(_close.transform, "Icon", UiIcons.Close, MapHudPalette.Ink);
            _close.onClick.AddListener(() => Close());

            _note = Line(_panel, "Note", FontStyle.Normal, MapHudPalette.InkMuted);
            _note.alignment = TextAnchor.MiddleRight;
            _loginTitle = Line(_panel, "LoginTitle", FontStyle.Bold, MapHudPalette.InkSecondary);
            _streak = Line(_panel, "Streak", FontStyle.Normal, MapHudPalette.InkSecondary);
            for (var i = 0; i < _tiles.Length; i++)
                _tiles[i] = MakeTile(_panel, i + 1);
            _today = Round(_panel, "Today", MapHudPalette.CardGlass, UiMetrics.RadiusCard, false);
            // The light stops at the card's round corners.
            var window = Round(_today.transform, "Window", Color.white, UiMetrics.RadiusCard, false);
            window.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            _todayWindow = window.rectTransform;
            _todayLight = Lit(_todayWindow, AmberLight);
            _todayEdge = Edge(_today, MapHudPalette.CyanLine, UiMetrics.RadiusCard);
            _todayPicture = Picture(_today.transform);
            _todayTitle = Line(_panel, "TodayTitle", FontStyle.Bold, MapHudPalette.Ink);
            _todayNext = Line(_panel, "TodayNext", FontStyle.Normal, MapHudPalette.InkSecondary);
            MakeClaim();

            _questTitle = Line(_panel, "QuestTitle", FontStyle.Bold, MapHudPalette.InkSecondary);
            _reset = Line(_panel, "Reset", FontStyle.Normal, MapHudPalette.InkMuted);
            _reset.alignment = TextAnchor.MiddleRight;
            for (var i = 0; i < _rows.Length; i++)
            {
                var slot = i;
                _rows[i] = MakeRow(_panel, "Quest" + i);
                _rows[i].Action.onClick.AddListener(() => ClaimQuest(slot));
            }

            // Opening fades the screen in (Effects quality Low: at once).
            UiPanelFade.Attach(_panel.gameObject);
            _panel.gameObject.SetActive(false);
            _blocker.gameObject.SetActive(false);
        }

        /// <summary>The kit's primary button takes its sizes when it is made: made again when the screen's unit changes.</summary>
        void MakeClaim()
        {
            var active = _claim != null && _claim.gameObject.activeSelf;
            var words = _claimLabel != null ? _claimLabel.text : string.Empty;
            var ready = _claim != null && _claim.interactable;
            if (_claim != null)
            {
                var old = _claim.gameObject;
                old.SetActive(false);
                old.transform.SetParent(null, false);
                if (Application.isPlaying)
                    Destroy(old);
                else
                    DestroyImmediate(old);
            }

            _claim = UiButtons.Primary(_panel, "ClaimLogin", _unit);
            _claim.onClick.AddListener(() => TapLogin());
            var face = _claim.GetComponent<UiButtonFace>();
            _claimLabel = face.Label;
            _claimLabel.text = words;
            if (ready)
                face.Enable();
            else
                face.Disable(null);
            _claim.gameObject.SetActive(active);
        }

        /// <summary>Corners and lines for <paramref name="unit"/> canvas units per point.</summary>
        void Refit(float unit)
        {
            if (Mathf.Abs(unit - _unit) < 0.0005f)
                return;
            _unit = unit;
            UiGlass.Refit(_panel, UiMetrics.RadiusPanel, UiShapes.PanelShadowOffset, UiShapes.PanelShadowBlur, unit);
            for (var i = 0; i < _rounded.Count; i++)
                _rounded[i].Key.pixelsPerUnitMultiplier = UiShapes.MasterRadius / Mathf.Max(0.01f, _rounded[i].Value * unit);
            MakeClaim();
        }

        Image Round(Transform parent, string name, Color color, float radius, bool raycast)
        {
            var image = Fill(parent, name, color, raycast);
            UiShapes.Round(image, UiShapes.Fill(), radius);
            _rounded.Add(new KeyValuePair<Image, float>(image, radius));
            return image;
        }

        Image Edge(Image plate, Color color, float radius)
        {
            var line = UiGlass.Outline(plate.transform, color, radius, UiMetrics.LineWidth, 1f);
            _rounded.Add(new KeyValuePair<Image, float>(line, radius));
            return line;
        }

        /// <summary>A mark at the foot of a day.</summary>
        static void Foot(RectTransform rect, float size, float y)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(Mathf.Max(1f, size), Mathf.Max(1f, size));
            rect.anchoredPosition = new Vector2(0f, y);
        }

        static Image Lit(Transform parent, Color color)
        {
            var image = Fill(parent, "Light", color, false);
            image.sprite = UiShapes.Light();
            return image;
        }

        static Image Picture(Transform parent)
        {
            var image = Fill(parent, "Picture", Color.white, false);
            image.preserveAspect = true;
            return image;
        }

        Tile MakeTile(Transform parent, int day)
        {
            var tile = new Tile();
            tile.Face = Round(parent, "Day" + day, MapHudPalette.CardGlass, UiMetrics.RadiusBadge, false);
            tile.Rect = tile.Face.rectTransform;
            tile.Light = Lit(tile.Rect, CyanLight);
            tile.Edge = Edge(tile.Face, MapHudPalette.LineQuiet, UiMetrics.RadiusBadge);
            tile.Picture = Picture(tile.Rect);
            tile.Picture.sprite = DailyPictures.Day(day);
            tile.Picture.enabled = tile.Picture.sprite != null;
            tile.Day = Line(tile.Rect, "Day", FontStyle.Normal, MapHudPalette.InkSecondary);
            tile.Day.alignment = TextAnchor.MiddleCenter;
            tile.Amount = Line(tile.Rect, "Amount", FontStyle.Bold, MapHudPalette.Ink);
            tile.Amount.alignment = TextAnchor.MiddleCenter;
            tile.Check = Icon(tile.Rect, "Claimed", UiIcons.Picked, MapHudPalette.Cyan);
            tile.Check.gameObject.SetActive(false);
            tile.GoldPlate = Round(tile.Rect, "GoldPlate", GoldBack, UiMetrics.RadiusBadge, false);
            tile.GoldPlate.gameObject.SetActive(false);
            tile.GoldSign = MapPackWidgets.Gold(tile.GoldPlate.transform, "GoldSign", 0f, 0f, 12f, 1f);
            tile.Gold = Line(tile.GoldPlate.transform, "Gold", FontStyle.Bold, MapHudPalette.Amber);
            tile.Gold.verticalOverflow = VerticalWrapMode.Overflow;
            tile.Rect.gameObject.SetActive(false);
            return tile;
        }

        Row MakeRow(Transform parent, string name)
        {
            var row = new Row();
            row.Face = Round(parent, name, MapHudPalette.CardGlass, UiMetrics.RadiusCard, false);
            row.Rect = row.Face.rectTransform;
            row.Edge = Edge(row.Face, MapHudPalette.LineQuiet, UiMetrics.RadiusCard);
            row.Picture = Picture(row.Rect);
            var window = Round(row.Rect, "City", MapPackWidgets.Base, UiMetrics.RadiusIconButton, false);
            window.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            row.CityWindow = window.rectTransform;
            row.City = MapPackWidgets.Picture(row.CityWindow, "Banner", null, 0f, 0f, 0f, 0f, 0.5f, 0.5f, 1f);
            row.City.enabled = true;
            OverlayWidgets.Stretch(row.City.rectTransform);
            row.CityWindow.gameObject.SetActive(false);
            row.Go = Icon(row.Rect, "Go", UiIcons.StepNext, MapHudPalette.InkMuted);
            row.Title = Line(row.Rect, "Title", FontStyle.Bold, MapHudPalette.Ink);
            row.Bar = Round(row.Rect, "Bar", MapHudPalette.Well, 3f, false).rectTransform;
            var fill = Round(row.Bar, "Fill", MapHudPalette.Cyan, 3f, false);
            row.Fill = fill.rectTransform;
            row.Fill.anchorMin = Vector2.zero;
            row.Fill.anchorMax = new Vector2(0f, 1f);
            row.Fill.offsetMin = Vector2.zero;
            row.Fill.offsetMax = Vector2.zero;
            row.Progress = Line(row.Rect, "Progress", FontStyle.Bold, MapHudPalette.InkSecondary);
            row.Progress.alignment = TextAnchor.MiddleRight;
            row.Reward = Line(row.Rect, "Reward", FontStyle.Bold, MapHudPalette.Amber);
            row.Action = MakeButton(row.Rect, "Action", MapHudPalette.CyanFill, out row.ActionLabel);
            row.ActionFace = row.Action.GetComponent<Image>();
            UiShapes.Round(row.ActionFace, UiShapes.Fill(), UiMetrics.RadiusCard);
            _rounded.Add(new KeyValuePair<Image, float>(row.ActionFace, UiMetrics.RadiusCard));
            row.ActionEdge = Edge(row.ActionFace, MapHudPalette.Cyan, UiMetrics.RadiusCard);
            row.Taken = Icon(row.Action.transform, "Taken", UiIcons.Picked, Quiet);
            row.Taken.gameObject.SetActive(false);
            row.Rect.gameObject.SetActive(false);
            return row;
        }

        Button MakeButton(Transform parent, string name, Color face, out Text label)
        {
            var image = Fill(parent, name, face, true);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.1f, 1.1f, 1.1f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.disabledColor = Color.white;
            button.colors = colors;
            label = Line(image.transform, "Label", FontStyle.Bold, MapHudPalette.Ink);
            label.alignment = TextAnchor.MiddleCenter;
            return button;
        }

        /// <summary>A quest's "Collect" is a lit cyan button; before and after it is only a quiet word, no plate.</summary>
        static void SetAction(Row row, bool waits, bool interactable)
        {
            row.Action.interactable = interactable;
            row.ActionLabel.color = waits ? interactable ? MapHudPalette.Ink : MapHudPalette.InkSecondary : MapHudPalette.InkMuted;
            row.ActionFace.color = waits ? MapHudPalette.CyanFill : Clear;
            row.ActionEdge.color = waits ? interactable ? MapHudPalette.Cyan : MapHudPalette.CyanLine : Clear;
        }

        static void HideRow(Row row)
        {
            SetActive(row.Rect.gameObject, false);
            row.CanClaim = false;
            row.Slot = string.Empty;
        }

        static void SetActive(GameObject item, bool active)
        {
            if (item.activeSelf != active)
                item.SetActive(active);
        }

        int CountTiles()
        {
            var n = 0;
            for (var i = 0; i < _tiles.Length; i++)
            {
                if (_tiles[i] != null && Visible(_tiles[i].Rect))
                    n++;
            }

            return n;
        }

        int CountRows()
        {
            var n = 0;
            for (var i = 0; i < _rows.Length; i++)
            {
                if (_rows[i] != null && Visible(_rows[i].Rect))
                    n++;
            }

            return n;
        }

        static bool Visible(RectTransform rect)
        {
            return rect != null && rect.gameObject.activeInHierarchy;
        }

        static string Shown(Text text)
        {
            return text != null && text.gameObject.activeInHierarchy ? text.text : string.Empty;
        }

        // ---- Widgets and placement helpers ----

        Text Line(Transform parent, string name, FontStyle style, Color color)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var text = item.GetComponent<Text>();
            text.font = UiFonts.For(style == FontStyle.Bold);
            text.fontStyle = FontStyle.Normal;
            text.color = color;
            text.alignment = TextAnchor.MiddleLeft;
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.text = string.Empty;
            return text;
        }

        static Image Icon(Transform parent, string name, string icon, Color color)
        {
            var image = Fill(parent, name, color, false);
            image.sprite = UiIcons.Get(icon);
            image.preserveAspect = true;
            image.enabled = image.sprite != null;
            return image;
        }

        static Image Fill(Transform parent, string name, Color color, bool raycast)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var image = item.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        static void Clip(Text text)
        {
            if (text == null || string.IsNullOrEmpty(text.text))
                return;

            var width = text.rectTransform.rect.width;
            if (width > 8f)
                text.text = MapManagementLayout.ClipLine(text, text.text, width);
        }

        void Place(RectTransform rect, Rect screen)
        {
            var scale = _metrics.CanvasScale;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(screen.x / scale, screen.y / scale);
            rect.sizeDelta = new Vector2(screen.width / scale, screen.height / scale);
        }

        /// <summary>A screen rect relative to the panel's bottom-left, in canvas units.</summary>
        Rect Local(Rect screen)
        {
            var scale = _metrics.CanvasScale;
            var panel = _metrics.Panel;
            return new Rect((screen.x - panel.x) / scale, (screen.y - panel.y) / scale, screen.width / scale, screen.height / scale);
        }

        static void PlaceLocal(RectTransform rect, Rect local)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(local.x, local.y);
            rect.sizeDelta = new Vector2(local.width, local.height);
        }

        static void Inset(RectTransform rect, float left, float right, float bottom = 0f, float top = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, top);
        }

        /// <summary>A full-width child placed from the top of its parent.</summary>
        static void PlaceTop(RectTransform rect, float pad, float y, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.offsetMin = new Vector2(pad, -(y + height));
            rect.offsetMax = new Vector2(-pad, -y);
        }

        static void PlaceLine(RectTransform rect, float left, float right, float top, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.offsetMin = new Vector2(left, -(top + height));
            rect.offsetMax = new Vector2(-right, -top);
        }
    }
}
