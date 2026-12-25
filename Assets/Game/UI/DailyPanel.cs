using System;
using System.Collections.Generic;
using System.Globalization;
using LogistiCore.Backend;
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
    /// between the shared top bar and the tab bar. Left: the 7-day login reward strip (today highlighted,
    /// collected days checked, the streak line and the claim button). Right: today's three quests with
    /// progress, reward and a claim button, and the time to the next UTC+3 day. It reads an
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

        sealed class Tile
        {
            public RectTransform Rect;
            public Image Face;
            public Image Edge;
            public Text Day;
            public Text Amount;
            public Image Check;
            public Image Special;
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
            public Image Icon;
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
            public string Difficulty = string.Empty;
            public string Name = string.Empty;
            public string RewardLine = string.Empty;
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
        bool _copyMissing;
        long _shownSecond = long.MinValue;
        string _messageKey = string.Empty;
        bool _messageIsError;
        ClientDailyState _shown;
        int _claimLevel;
        bool _claimLogin;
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
        public string RowIconName(int i) => i >= 0 && i < _rows.Length && _rows[i].Icon.sprite != null ? _rows[i].Icon.sprite.name : string.Empty;

        /// <summary>The row's own button while a tap on the quest leads somewhere (road: the map, facility: the Facility); else null.</summary>
        internal Button RowOpenButton(int i) => i >= 0 && i < _rows.Length && _rows[i].Open != null && _rows[i].Open.enabled ? _rows[i].Open : null;

        /// <summary>Opens a tab; tests replace it.</summary>
        internal Action<AppTab> Navigate = AppNavigation.ShowTab;
        public float RowFillAmount(int i) => i >= 0 && i < _rows.Length ? _rows[i].Fill.anchorMax.x : 0f;

        /// <summary>Every text the screen draws, for the minimum-size and no-key checks.</summary>
        public Text[] Texts => GetComponentsInChildren<Text>(true);

        internal RectTransform PanelRect => _panel;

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
            if (RewardMoments.FromDailyClaim(reward, _claimLogin, _claimLevel, moments) == 0)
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
                _listening = true;
            }

            _dirty = true;
        }

        void OnDisable()
        {
            if (_listening)
            {
                LocalizationSettings.SelectedLocaleChanged -= OnLocale;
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
                // The last day of the cycle is the big one: its medal stays until it is collected.
                var last = day == DailyLayout.Days;
                SetActive(tile.Special.gameObject, !tile.Claimed && (last || tile.Today));
                // A day with Gold shows it where the medal was.
                var gold = !tile.Claimed && i < login.Rewards.Length ? login.Rewards[i].Gold : 0;
                tile.Gold.text = gold > 0 ? "+" + gold.ToString("N0", culture) : string.Empty;
                SetActive(tile.GoldSign.gameObject, gold > 0);
                if (gold > 0)
                    SetActive(tile.Special.gameObject, false);
                tile.Special.sprite = UiIcons.Get(last ? UiIcons.SpeedPremium : UiIcons.Daily);
                var open = tile.Today && !tile.Claimed;
                tile.Face.color = open ? MapHudPalette.CyanFill : tile.Claimed ? QuietPlate : MapHudPalette.CardGlass;
                tile.Edge.color = open ? MapHudPalette.Cyan : tile.Claimed ? Clear : last ? MapHudPalette.CyanLine : MapHudPalette.LineQuiet;
                tile.Day.color = open ? MapHudPalette.Ink : tile.Claimed ? Quiet : MapHudPalette.InkSecondary;
                tile.Amount.color = tile.Claimed ? Quiet : open || last ? MapHudPalette.Amber : MapHudPalette.InkSecondary;
            }

            _canClaimLogin = login.ClaimableToday;
            _claimLabel.text = _canClaimLogin
                ? Format(Lookup(OpsContent.DailyLoginClaim), Money(login.TodayRewardMinor, state, culture) + (login.TodayGold > 0 ? " + " + MapPackCopy.Gold(login.TodayGold) : string.Empty))
                : Lookup(OpsContent.DailyLoginClaimed);
            var claimFace = _claim.GetComponent<UiButtonFace>();
            if (_canClaimLogin && !_pending)
                claimFace.Enable();
            else
                claimFace.Disable(null);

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
                row.Icon.sprite = UiIcons.Get(DailyCopy.QuestIcon(quest));
                SetTab(i, DailyCopy.QuestTab(quest));
                row.Difficulty = Lookup(DailyCopy.DifficultyKey(quest.Slot));
                row.Name = QuestTitle(quest, culture);
                row.Title.text = Join(row.Difficulty, row.Name);
                row.Progress.text = Format(progressTemplate, quest.Progress.ToString("N0", culture), quest.Target.ToString("N0", culture));
                var xp = quest.RewardXp > 0 ? Format(xpTemplate, quest.RewardXp.ToString("N0", culture)) : string.Empty;
                row.RewardLine = JoinWide(Money(quest.RewardMinor, state, culture), xp);
                row.Reward.text = row.RewardLine;
                row.Fill.anchorMax = new Vector2(DailyCopy.Fill(quest), 1f);
                // A reward that waits stands out; one that was taken steps back.
                var waits = quest.Claimable;
                row.Face.color = quest.Claimed ? QuietPlate : MapHudPalette.CardGlass;
                row.Edge.color = waits ? MapHudPalette.CyanLine : quest.Claimed ? Clear : MapHudPalette.LineQuiet;
                row.Fill.GetComponent<Image>().color = quest.Claimed ? Quiet : MapHudPalette.Cyan;
                row.Icon.color = quest.Claimed ? Quiet : MapHudPalette.Cyan;
                row.Title.color = quest.Claimed ? MapHudPalette.InkMuted : MapHudPalette.Ink;
                row.Progress.color = quest.Claimed ? Quiet : waits ? MapHudPalette.Cyan : MapHudPalette.InkSecondary;
                row.Reward.color = quest.Claimed ? Quiet : MapHudPalette.Amber;
                SetActive(row.Taken.gameObject, quest.Claimed);
                row.CanClaim = quest.Claimable;
                row.ActionLabel.text = quest.Claimed ? claimed : quest.Claimable ? claim : running;
                SetAction(row, quest.Claimable, quest.Claimable && !_pending);
            }

            if (_messageKey.Length > 0)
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

            _note.color = _messageIsError && _messageKey.Length > 0 ? MapHudPalette.Warn : MapHudPalette.InkMuted;
            Layout();
            return title.Length > 0 && _streak.text.Length > 0 && claim.Length > 0 && !_copyMissing;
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
                return Format(template, quest.MinDistanceKm.ToString("N0", culture));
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
            PlaceLocal(_title.rectTransform, new Rect(titleX, header.y, Mathf.Max(1f, close.x - demoW - pad - titleX), header.height));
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
                var line = Mathf.Min(local.height / 3f, m.Canvas(DailyLayout.CaptionPoints * 1.6f));
                PlaceTop(tile.Day.rectTransform, 2f, local.height * 0.08f, line);
                PlaceTop(tile.Amount.rectTransform, 2f, local.height * 0.08f + line, line);
                tile.Day.fontSize = captionFont;
                Clip(tile.Day);
                MapTextFit.Line(tile.Amount, tile.Amount.text, m.CanvasFont(DailyLayout.ButtonPoints), captionFont);
                tile.Amount.verticalOverflow = VerticalWrapMode.Overflow;
                var check = Mathf.Min(local.width * 0.5f, local.height - local.height * 0.08f - line * 2f, m.Canvas(18f));
                Foot(tile.Check.rectTransform, check, local.height * 0.1f);
                Foot(tile.Special.rectTransform, check, local.height * 0.1f);
                tile.Gold.fontSize = m.CanvasFont(DailyLayout.ButtonPoints);
                var goldText = tile.Gold.text.Length > 0 ? tile.Gold.preferredWidth + 1f : 1f;
                Foot(tile.GoldSign.rectTransform, check, local.height * 0.1f);
                Foot(tile.Gold.rectTransform, check, local.height * 0.1f);
                tile.Gold.rectTransform.sizeDelta = new Vector2(goldText, Mathf.Max(1f, check));
                tile.GoldSign.rectTransform.anchoredPosition += new Vector2(-(goldText + 3f) * 0.5f, 0f);
                tile.Gold.rectTransform.anchoredPosition += new Vector2((check + 3f) * 0.5f, 0f);
            }

            PlaceLocal((RectTransform)_claim.transform, Local(m.Claim));
            UiButtons.FillHeight(_claim);
            _claimLabel.fontSize = buttonFont;
            Clip(_claimLabel);

            // Quests.
            var questTitle = Local(m.QuestTitle);
            PlaceLocal(_questTitle.rectTransform, new Rect(questTitle.x, questTitle.y, questTitle.width * 0.5f, questTitle.height));
            PlaceLocal(_reset.rectTransform, new Rect(questTitle.x + questTitle.width * 0.5f, questTitle.y, questTitle.width * 0.5f, questTitle.height));
            _questTitle.fontSize = sectionFont;
            _reset.fontSize = captionFont;
            Clip(_questTitle);
            Clip(_reset);
            for (var i = 0; i < _rows.Length; i++)
                LayoutRow(_rows[i], Local(m.Row(i)), Local(m.RowButton(i)), pad, bodyFont, captionFont);

            PlaceLocal(_note.rectTransform, Local(m.Note));
            _note.fontSize = captionFont;
            Clip(_note);
        }

        void LayoutRow(Row row, Rect local, Rect button, float pad, int bodyFont, int captionFont)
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

            var right = local.width - (button.x - local.x) + pad * 0.5f;
            // Three lines close together in the middle of the row, whatever its height: words, bar, reward.
            var line = Mathf.Min((local.height - pad * 0.5f) / 3f, _metrics.Canvas(17f));
            var first = (local.height - line * 3f) * 0.5f;
            var icon = _metrics.Canvas(DailyLayout.QuestIconPoints);
            PlaceLocal((RectTransform)row.Icon.transform, new Rect(pad, (local.height - icon) * 0.5f, icon, icon));
            var left = pad + icon + pad * 0.8f;
            var go = _metrics.Canvas(DailyLayout.QuestGoPoints);
            // The arrow ends the middle line, beside the count.
            PlaceLocal((RectTransform)row.Go.transform, new Rect(local.width - right - go, (local.height - go) * 0.5f, go, go));
            PlaceLine(row.Title.rectTransform, left, right, first, line);
            // The icon takes from the title's line: a long one steps down a little before it is cut.
            // Still too long (a 16:9 phone): the difficulty moves to the reward's line, so nothing is cut.
            var least = Mathf.Max(Mathf.FloorToInt(bodyFont * 0.85f), _metrics.CanvasFont(DailyLayout.MinReadablePoints) - 2);
            var whole = Join(row.Difficulty, row.Name);
            MapTextFit.Line(row.Title, whole, bodyFont, least);
            var moved = row.Title.text != whole && !string.IsNullOrEmpty(row.Difficulty);
            if (moved)
                MapTextFit.Line(row.Title, row.Name, bodyFont, least);
            row.Reward.text = moved ? JoinWide(row.Difficulty, row.RewardLine) : row.RewardLine ?? string.Empty;
            // The line is lower than the font's own height: truncating would drop the whole title.
            row.Title.verticalOverflow = VerticalWrapMode.Overflow;

            // Progress bar with the count at its right, in the middle line.
            var countW = _metrics.Canvas(44f);
            var countRight = right + go + pad * 0.3f;
            var barH = Mathf.Max(2f, _metrics.Canvas(6f));
            var barTop = first + line + (line - barH) * 0.5f;
            PlaceLine(row.Bar, left, countRight + countW + pad * 0.5f, barTop, barH);
            PlaceLine(row.Progress.rectTransform, Mathf.Max(left, local.width - countRight - countW), countRight, first + line, line);
            row.Progress.fontSize = captionFont;
            PlaceLine(row.Reward.rectTransform, left, right, first + line * 2f, line);
            row.Reward.fontSize = captionFont;
            Clip(row.Reward);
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

            _loginTitle = Line(_panel, "LoginTitle", FontStyle.Bold, MapHudPalette.InkSecondary);
            _streak = Line(_panel, "Streak", FontStyle.Normal, MapHudPalette.InkSecondary);
            for (var i = 0; i < _tiles.Length; i++)
                _tiles[i] = MakeTile(_panel, "Day" + (i + 1));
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

            _note = Line(_panel, "Note", FontStyle.Normal, MapHudPalette.InkMuted);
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
            _claim.onClick.AddListener(() => ClaimLogin());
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

        Tile MakeTile(Transform parent, string name)
        {
            var tile = new Tile();
            tile.Face = Round(parent, name, MapHudPalette.CardGlass, UiMetrics.RadiusBadge, false);
            tile.Rect = tile.Face.rectTransform;
            tile.Edge = Edge(tile.Face, MapHudPalette.LineQuiet, UiMetrics.RadiusBadge);
            tile.Day = Line(tile.Rect, "Day", FontStyle.Normal, MapHudPalette.InkSecondary);
            tile.Day.alignment = TextAnchor.MiddleCenter;
            tile.Amount = Line(tile.Rect, "Amount", FontStyle.Bold, MapHudPalette.Ink);
            tile.Amount.alignment = TextAnchor.MiddleCenter;
            tile.Check = Icon(tile.Rect, "Claimed", UiIcons.Picked, Quiet);
            tile.Check.gameObject.SetActive(false);
            tile.Special = Icon(tile.Rect, "Special", UiIcons.Daily, MapHudPalette.Cyan);
            tile.Special.gameObject.SetActive(false);
            tile.GoldSign = MapPackWidgets.Gold(tile.Rect, "GoldSign", 0f, 0f, 18f, 1f);
            tile.GoldSign.gameObject.SetActive(false);
            tile.Gold = Line(tile.Rect, "Gold", FontStyle.Bold, MapHudPalette.Amber);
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
            row.Icon = Icon(row.Rect, "Icon", UiIcons.Daily, MapHudPalette.Cyan);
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

        static void Inset(RectTransform rect, float left, float right)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, 0f);
            rect.offsetMax = new Vector2(-right, 0f);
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
