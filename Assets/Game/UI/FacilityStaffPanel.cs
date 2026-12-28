using System;
using System.Collections.Generic;
using System.Globalization;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// The staff's half of the Facility panel (personel işe alım), in the facility shell's overlay canvas. A Staff button
    /// (bottom right, left of Build) opens it at the bottom centre; "Build" beside it on the header opens the other half
    /// (<see cref="FacilityPanelHeader"/>). One card per role stands side by side: the role's picture and name, how many
    /// work there of the limit, what one does and earns, the levels, and one button with the price. Choosing a level that
    /// is not open yet shows its numbers and the level that opens it. Tapping how many work there keeps that role's card
    /// and lists its employees beside it, each with a small Dismiss button that asks before it sends.
    /// It reads an <see cref="IFacilityStaffSource"/>; every number is the source's. Hire and Dismiss send one intent each
    /// and are never retried. Texts are rewritten only when the roster, the locale or the layout changes; the roster is
    /// read again every <see cref="RefreshSeconds"/> while open.
    /// In play only the Staff button is made with the Facility screen; the panel itself is made the first time
    /// it opens, in the same frame. In Edit Mode it is made at once.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityStaffPanel : MonoBehaviour
    {
        public const string ObjectName = "FacilityStaffPanel";
        public const string EntryName = "StaffEntry";
        public const string ScreenName = "StaffScreen";
        public const string ConfirmName = "StaffConfirm";
        public const int MaxEmployees = 16;
        public const int MaxRoles = 3;
        public const int MaxLevels = 5;
        public const float RefreshSeconds = 2f;

        const float FadeFrom = 0.55f;
        const float BadgeInsetPoints = 6f;
        const float LevelTrackInset = 2f;

        /// <summary>
        /// The brightest thing that passes behind the panel: a white trailer side or a road arrow in the yard.
        /// </summary>
        static readonly Color YardLight = new Color(0xE0 / 255f, 0xDC / 255f, 0xD0 / 255f, 1f);

        /// <summary>
        /// The panel's glass: the map's glass colour, as full as the city panel. The city panel usually lies over the
        /// map's middle tone (<see cref="MapHudPalette.MapTone"/>), which shows through it as an even dark; the yard
        /// behind this panel is far brighter, so the same alpha let trailers and road arrows show through the cards.
        /// Here the alpha is chosen so the yard's brightest surface leaks no more light than the map's middle tone
        /// leaks through the city panel (owner, 18 December: as full as the city panel, the text readable).
        /// </summary>
        internal static Color PanelGlass
        {
            get
            {
                var glass = MapHudPalette.Glass;
                var leak = (1f - glass.a) * Luminance(MapHudPalette.MapTone) / Mathf.Max(1e-4f, Luminance(YardLight));
                glass.a = Mathf.Clamp01(1f - leak);
                return glass;
            }
        }

        static float Luminance(Color color)
        {
            return 0.2126f * Mathf.GammaToLinearSpace(color.r)
                + 0.7152f * Mathf.GammaToLinearSpace(color.g)
                + 0.0722f * Mathf.GammaToLinearSpace(color.b);
        }

        sealed class Level
        {
            public Button Button;
            public Image Plate;
            public Image Lock;
            public Text Label;
            public string Text = string.Empty;
        }

        sealed class RoleCard
        {
            public FacilityPictureCard View;
            public RectTransform Rect;
            public Text Name;
            public Button Count;
            public Image CountPlate;
            public Image CountIcon;
            public Text CountLabel;
            public Image CountArrow;
            public Image EffectIcon;
            public Text Effect;
            public Image PayIcon;
            public Text Pay;
            public Image Track;
            public readonly Level[] Levels = new Level[MaxLevels];
            public Image TagPlate;
            public Text Tag;
            public UiLevelTag LevelTag;
            public FacilityPriceButton Hire;

            // What the card says, whole; the labels show it as far as it fits.
            public string Role = string.Empty;
            public string NameText = string.Empty;
            public string CountText = string.Empty;
            public string EffectText = string.Empty;
            public string PayText = string.Empty;
            public string TagText = string.Empty;
            public int Hired;
            public int LevelCount;
            public int Chosen;
            public FacilityStaffOption Option;
            public bool Locked;
            public bool CanAct;
        }

        sealed class Row
        {
            public RectTransform Rect;
            public Text Title;
            public Image EffectIcon;
            public Text Effect;
            public Text Pay;
            public Image PayIcon;
            public Button Action;
            public UiButtonFace Face;
            public Text ActionLabel;
            public string TitleText = string.Empty;
            public string EffectText = string.Empty;
            public string PayText = string.Empty;
            public string Id = string.Empty;
            public string Role = string.Empty;
        }

        IFacilityStaffSource _source;

        Button _entry;
        Text _entryLabel;
        Image _entryIcon;
        RectTransform _panel;
        UiPanelFade _fade;
        FacilityPanelHeader _header;
        RectTransform _team;
        Button _teamBack;
        Image _teamArrow;
        Text _teamTitle;
        Text _teamHint;
        RectTransform _viewport;
        RectTransform _content;
        ScrollRect _scroll;
        RectMask2D _listMask;
        Text _empty;
        Button _emptyAction;
        Text _emptyActionLabel;
        bool _noRoster;
        bool _shownLoading;
        Image _veil;
        RectTransform _confirm;
        Text _confirmTitle;
        Text _confirmBody;
        Button _confirmKeep;
        Button _confirmFire;
        Text _confirmKeepLabel;
        Text _confirmFireLabel;
        readonly RoleCard[] _roles = new RoleCard[MaxRoles];
        readonly Row[] _employees = new Row[MaxEmployees];

        /// <summary>The level the player looks at, per role; a role that is not here shows its first.</summary>
        readonly Dictionary<string, int> _chosen = new Dictionary<string, int>(MaxRoles);

        /// <summary>The role whose employees are listed; empty while the three roles stand side by side.</summary>
        string _teamRole = string.Empty;

        FacilityStaffLayout.Metrics _metrics;
        float _unit;
        float _builtUnit;
        float _viewHeight;
        int _listSoftness = -1;
        int _listTop = -1;
        int _listBottom = -1;
        bool _built;
        bool _screenBuilt;
        bool _placed;
        bool _open;
        bool _entryHidden;
        bool _pending;
        bool _dirty = true;
        bool _listening;
        bool _confirmOpen;
        string _confirmId = string.Empty;
        string _confirmRole = string.Empty;
        float _clock;
        string _messageKey = string.Empty;
        bool _messageIsError;
        FacilityStaffRoster _shown;

        public IFacilityStaffSource Source => _source;

        /// <summary>A hire or a dismissal went through: the facility moments are read again.</summary>
        public event System.Action RosterChanged;

        /// <summary>The player tapped the "Build" tab: the screen opens the build half and closes this one.</summary>
        public event System.Action BuildAsked;
        public bool IsOpen => _open;
        public bool Pending => _pending;
        public bool EntryVisible => _entry != null && _entry.gameObject.activeSelf;
        public Button EntryButton => _entry;
        public Button CloseButton => WithScreen()._header.Close;
        internal Button BuildTabButton => WithScreen()._header.BuildTab;
        public FacilityStaffLayout.Metrics Metrics => _metrics;

        /// <summary>The name of the panel's open half ("Staff").</summary>
        public string TitleText => _header != null ? Shown(_header.StaffLabel) : string.Empty;
        public string DemoText => _header != null ? Shown(_header.Demo) : string.Empty;
        public string SummaryText => _header != null ? Shown(_header.Info) : string.Empty;

        /// <summary>The line under the totals: a command's result, who is missing to earn, or how the limits grow.</summary>
        public string NoteText => _header != null ? Shown(_header.More) : string.Empty;
        public string EmptyText => Shown(_empty);
        public string EntryText => Shown(_entryLabel);

        /// <summary>The key of the note line: the hold note, a result, or an error messageKey.</summary>
        public string MessageKey => _messageKey;

        /// <summary>True while the panel asks whether to dismiss an employee.</summary>
        public bool FireConfirmOpen => _confirmOpen;
        public string FireConfirmTitle => Shown(_confirmTitle);
        public Button FireConfirmKeepButton => WithScreen()._confirmKeep;
        public Button FireConfirmButton => WithScreen()._confirmFire;

        /// <summary>How many roles have a card on the screen: all of them, or the one whose employees are listed.</summary>
        public int RoleCards
        {
            get
            {
                var n = 0;
                for (var i = 0; i < _roles.Length; i++)
                    n += Visible(_roles[i]) ? 1 : 0;
                return n;
            }
        }

        public string RoleName(int role) => Of(role, c => c.NameText);
        public string RoleCount(int role) => Of(role, c => c.CountText);
        public string RoleEffect(int role) => Of(role, c => c.EffectText);
        public string RoleSalary(int role) => Of(role, c => c.PayText);

        /// <summary>The level that opens what the card shows ("Requires level 5"); empty when it is open.</summary>
        public string RoleLockText(int role) => Of(role, c => c.TagText);
        public int RoleLevels(int role) => Visible(At(role)) ? _roles[role].LevelCount : 0;
        public string LevelText(int role, int level) => Of(role, c => level >= 0 && level < c.LevelCount ? c.Levels[level].Text : string.Empty);
        public bool LevelLocked(int role, int level) => Visible(At(role)) && level >= 0 && level < _roles[role].LevelCount && _roles[role].Levels[level].Lock.gameObject.activeSelf;
        public int ChosenLevel(int role) => Visible(At(role)) ? _roles[role].Chosen : -1;

        /// <summary>The role's one button, with the price or why it cannot be hired now.</summary>
        public Button HireButton(int role) => role >= 0 && role < _roles.Length ? WithScreen()._roles[role].Hire.Button : null;
        public string HireText(int role) => Of(role, c => c.Hire.Text);
        public bool HireInteractable(int role) => Visible(At(role)) && _roles[role].Hire.Button.interactable;

        /// <summary>True for the role the player is pointed to: the cyan frame and the panel's one amber button.</summary>
        public bool RoleWanted(int role) => Visible(At(role)) && _roles[role].View.Wanted && _roles[role].Hire.Amber;
        internal Button CountButton(int role) => role >= 0 && role < _roles.Length ? WithScreen()._roles[role].Count : null;
        internal Button LevelButton(int role, int level) => role >= 0 && role < _roles.Length ? WithScreen()._roles[role].Levels[level].Button : null;
        internal bool RoleHasPicture(int role) => Visible(At(role)) && _roles[role].View.HasPicture;

        /// <summary>The sprite of a role's own icon on its card (tests: each role has its own).</summary>
        internal Sprite RoleSprite(int role) => Visible(At(role)) ? _roles[role].EffectIcon.sprite : null;

        /// <summary>True while one role's employees are listed beside its card.</summary>
        public bool TeamOpen => _teamRole.Length > 0;
        public string TeamTitle => Shown(_teamTitle);
        internal Button TeamBackButton => WithScreen()._teamBack;

        /// <summary>How many employees are listed (0 while the roles stand side by side).</summary>
        public int EmployeeRows
        {
            get
            {
                var n = 0;
                for (var i = 0; TeamOpen && i < _employees.Length; i++)
                    n += Visible(_employees[i]) ? 1 : 0;
                return n;
            }
        }

        public string EmployeeText(int index)
        {
            var row = index >= 0 && index < _employees.Length ? _employees[index] : null;
            return Visible(row) ? row.TitleText + "\n" + row.EffectText + "\n" + row.PayText : string.Empty;
        }

        public bool EmployeeInteractable(int index) => index >= 0 && index < _employees.Length && Visible(_employees[index]) && _employees[index].Action.interactable;
        public Button EmployeeButton(int index) => index >= 0 && index < _employees.Length ? WithScreen()._employees[index].Action : null;

        /// <summary>Every text the panel draws, for the minimum-size and no-key checks (the panel is made for it).</summary>
        public Text[] Texts => WithScreen().GetComponentsInChildren<Text>(true);

        internal Button EmptyAction => WithScreen()._emptyAction;
        internal RectTransform PanelRect => WithScreen()._panel;
        internal RectTransform EntryRect => _entry != null ? (RectTransform)_entry.transform : null;
        internal RectTransform RoleRect(int role) => role >= 0 && role < _roles.Length ? WithScreen()._roles[role].Rect : null;
        internal RectTransform EmployeeRect(int index) => index >= 0 && index < _employees.Length ? WithScreen()._employees[index].Rect : null;
        internal RectTransform ListViewport => WithScreen()._viewport;
        internal RectMask2D ListMask => WithScreen()._listMask;
        internal ScrollRect ListScroll => WithScreen()._scroll;

        /// <summary>True in play: the panel is made when first opened. False in Edit Mode: made with the button.</summary>
        static bool MakesScreenOnDemand => Application.isPlaying;

        /// <summary>True once the panel (not only its button) exists.</summary>
        internal bool ScreenBuilt => _screenBuilt;

        /// <summary>This component, with its panel made.</summary>
        FacilityStaffPanel WithScreen()
        {
            EnsureScreen();
            return this;
        }

        public static FacilityStaffPanel Attach(RectTransform root, Font font)
        {
            if (root == null)
                return null;

            var existing = root.GetComponentInChildren<FacilityStaffPanel>(true);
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
            var panel = item.AddComponent<FacilityStaffPanel>();
            panel.Build();
            return panel;
        }

        public void Bind(IFacilityStaffSource source)
        {
            _source = source;
            _pending = false;
            _messageKey = string.Empty;
            _shown = null;
            _dirty = true;
            CloseFireConfirm();
            Refresh();
        }

        public FacilityDemoStaffSource BindDemo()
        {
            var demo = new FacilityDemoStaffSource();
            Bind(demo);
            return demo;
        }

        /// <summary>Hides the Staff button while another surface (the build tray, bar or confirm) covers the frame.</summary>
        public void SetEntryHidden(bool hidden)
        {
            _entryHidden = hidden;
            ApplyVisibility();
        }

        public bool Open()
        {
            return Open(false);
        }

        /// <param name="quiet">True when it takes the place of the build half: the panel stays open for the player, so nothing fades or sounds.</param>
        internal bool Open(bool quiet)
        {
            if (_open || _source == null)
                return false;

            EnsureScreen();
            _open = true;
            _teamRole = string.Empty;
            _chosen.Clear();
            _source.Refresh();
            _clock = 0f;
            _dirty = true;
            Turn(quiet);
            Refresh();
            ScrollToTop();
            return true;
        }

        public bool Close()
        {
            return Close(false);
        }

        internal bool Close(bool quiet)
        {
            if (!_open)
                return false;

            _open = false;
            CloseFireConfirm();
            if (!_pending)
                _messageKey = string.Empty;
            Turn(quiet);
            return true;
        }

        void Turn(bool quiet)
        {
            if (_fade != null)
                _fade.Quiet = quiet;
            ApplyVisibility();
            if (_fade != null)
                _fade.Quiet = false;
        }

        /// <summary>Shows another level on a role's card: its price, salary and what one does, open or not. Sends nothing.</summary>
        public bool SelectLevel(int role, int level)
        {
            var card = At(role);
            if (!Visible(card) || level < 0 || level >= card.LevelCount)
                return false;

            _chosen[card.Role] = level;
            _dirty = true;
            Refresh();
            return true;
        }

        /// <summary>Lists a role's employees beside its card; false for a role nobody works in yet.</summary>
        public bool OpenTeam(int role)
        {
            var card = At(role);
            if (!_open || TeamOpen || !Visible(card) || card.Hired <= 0)
                return false;

            _teamRole = card.Role;
            _dirty = true;
            Refresh();
            ScrollToTop();
            return true;
        }

        /// <summary>Back to the three roles.</summary>
        public bool CloseTeam()
        {
            if (!TeamOpen)
                return false;

            _teamRole = string.Empty;
            CloseFireConfirm();
            _dirty = true;
            Refresh();
            return true;
        }

        /// <summary>
        /// Sends one hire intent for the level a role's card shows; false when it cannot be sent (no commands, a reply
        /// pending, the backend says it cannot be hired). Never retried.
        /// </summary>
        public bool Hire(int role)
        {
            var card = At(role);
            if (!CanSend() || !Visible(card) || !card.CanAct)
                return false;

            _pending = true;
            _messageKey = OpsContent.StaffBusy;
            _messageIsError = false;
            _dirty = true;
            Refresh();
            _source.Hire(card.Role, card.Option.Level, OnResult);
            return true;
        }

        /// <summary>Sends one dismiss intent for a hired employee row; never retried.</summary>
        public bool Fire(int employeeIndex)
        {
            if (!CanSend() || employeeIndex < 0 || employeeIndex >= _employees.Length)
                return false;

            var row = _employees[employeeIndex];
            if (!Visible(row) || row.Id.Length == 0)
                return false;

            _pending = true;
            _messageKey = OpsContent.StaffBusy;
            _messageIsError = false;
            _dirty = true;
            Refresh();
            _source.Fire(row.Id, OnResult);
            return true;
        }

        /// <summary>
        /// Dismissal cannot be taken back, so the Dismiss button only asks: this opens the question for an
        /// employee row. Nothing is sent until <see cref="ConfirmFire"/>.
        /// </summary>
        internal bool OpenFireConfirm(int employeeIndex)
        {
            if (!_open || employeeIndex < 0 || employeeIndex >= _employees.Length)
                return false;

            EnsureScreen();
            var row = _employees[employeeIndex];
            if (!Visible(row) || row.Id.Length == 0)
                return false;

            _confirmId = row.Id;
            _confirmRole = row.Role;
            _confirmOpen = true;
            _dirty = true;
            Refresh();
            return true;
        }

        /// <summary>The player said yes: closes the question and sends the one dismiss intent.</summary>
        public bool ConfirmFire()
        {
            if (!_confirmOpen)
                return false;

            var id = _confirmId;
            CloseFireConfirm();
            for (var i = 0; i < _employees.Length; i++)
            {
                if (Visible(_employees[i]) && _employees[i].Id == id)
                    return Fire(i);
            }

            return false;
        }

        /// <summary>The player kept the employee: closes the question, sends nothing.</summary>
        public void CloseFireConfirm()
        {
            if (!_confirmOpen)
                return;

            _confirmOpen = false;
            _confirmId = string.Empty;
            _confirmRole = string.Empty;
            ApplyVisibility();
        }

        bool CanSend()
        {
            return _open && !_pending && _source != null && _source.CommandsAvailable;
        }

        void OnResult(FacilityStaffResult result)
        {
            _pending = false;
            if (result.Ok)
            {
                RosterChanged?.Invoke();
                _messageKey = OpsContent.StaffDone;
                _messageIsError = false;
            }
            else if (result.ErrorCode == "LIVE_HOLD")
            {
                _messageKey = OpsContent.ErrorLiveHold;
                _messageIsError = false;
            }
            else
            {
                _messageKey = result.MessageKey;
                _messageIsError = true;
            }

            _shown = null;
            _dirty = true;
            if (this != null)
                Refresh();
        }

        void Awake()
        {
            Build();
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

            Tick(Time.deltaTime);
        }

        /// <summary>Reads the roster again every <see cref="RefreshSeconds"/> while open, then refreshes.</summary>
        public void Tick(float deltaTime)
        {
            if (_open && deltaTime > 0f && !float.IsInfinity(deltaTime))
            {
                _clock += deltaTime;
                if (_clock >= RefreshSeconds)
                {
                    _clock = 0f;
                    _shown = null;
                }
            }

            Refresh();
        }

        public void Apply(float screenWidth, float screenHeight, Rect safeArea)
        {
            _metrics = FacilityStaffLayout.Evaluate(screenWidth, screenHeight, safeArea);
            var unit = Mathf.Max(0.01f, _metrics.Canvas(1f));
            var remake = _built && Mathf.Abs(unit - _builtUnit) > 0.0005f;
            _unit = unit;
            if (remake)
                Rebuild();
            else
                Build();
            _placed = true;
            Layout();
            _dirty = true;
            Refresh();
        }

        /// <summary>
        /// Writes the screen rects (pixels) of what the panel shows (the Staff button; the whole
        /// panel while open) after <paramref name="count"/> rects already in <paramref name="into"/>;
        /// returns the new count. The HUD keeps its world labels clear of them. Allocates nothing.
        /// </summary>
        public int CollectSurfaces(Rect[] into, int count)
        {
            if (into == null || !_placed)
                return count;

            if (_open && count < into.Length)
                into[count++] = _metrics.Panel;
            else if (EntryVisible && count < into.Length)
                into[count++] = _metrics.Entry;
            return count;
        }

        public void Refresh()
        {
            if (!_built)
                return;

            ApplyVisibility();
            var roster = default(FacilityStaffRoster);
            var has = _source != null && _source.TryGetRoster(out roster) && roster != null;
            var loading = !has && _source != null && _source.Loading;
            if (!_dirty && ReferenceEquals(roster, _shown) && loading == _shownLoading)
                return;

            _shownLoading = loading;

            if (Present(has ? roster : null))
            {
                _dirty = false;
                _shown = has ? roster : null;
            }
        }

        void ApplyVisibility()
        {
            if (!_built)
                return;

            Show(_entry.gameObject, _source != null && !_open && !_entryHidden);
            if (!_screenBuilt)
                return;

            Show(_panel.gameObject, _open);
            Show(_veil.gameObject, _open && _confirmOpen);
            Show(_confirm.gameObject, _open && _confirmOpen);
        }

        /// <summary>Writes every line. False while the tables are not loaded yet (tried again next frame).</summary>
        bool Present(FacilityStaffRoster roster)
        {
            var culture = LocaleService.CurrentCulture;
            var entry = Lookup(OpsContent.StaffOpen);
            _entryLabel.text = entry;
            if (!_screenBuilt)
            {
                // Only the Staff button exists so far; opening writes the panel.
                Layout();
                return entry.Length > 0;
            }

            var title = Lookup(OpsContent.StaffTitle);
            var demo = _source != null && _source.IsDemo;
            var commands = _source != null && _source.CommandsAvailable;
            _header.Write(Lookup(OpsContent.BuildTab), title, demo ? Lookup(OpsContent.FacilityDemo) : string.Empty);

            _noRoster = roster == null;
            if (roster == null)
            {
                _teamRole = string.Empty;
                for (var i = 0; i < _roles.Length; i++)
                    Show(_roles[i].Rect.gameObject, false);
                for (var i = 0; i < _employees.Length; i++)
                    Show(_employees[i].Rect.gameObject, false);
                // Still reading says so; a read that brought nothing says so and offers to read again.
                _empty.text = Lookup(_shownLoading ? OpsContent.StaffLoading : OpsContent.StaffUnavailable);
                _empty.color = _shownLoading ? MapHudPalette.InkSecondary : MapHudPalette.Warn;
                _emptyActionLabel.text = Lookup(OpsContent.SetupRetry);
                _header.Say(string.Empty, string.Empty, MapHudPalette.InkSecondary);
                CloseFireConfirm();
                Layout();
                return entry.Length > 0;
            }

            var headcount = Format(Lookup(OpsContent.StaffHeadcount), roster.TotalHired.ToString("N0", culture), roster.MaxStaffTotal.ToString("N0", culture));
            var salaries = Format(Lookup(OpsContent.StaffSalaries), Money(roster.SalaryPerHour, roster, culture), string.Empty);
            PresentTeam(roster, commands, culture);

            // The line under the totals: a command's result, or, with live commands, who is still missing or how the limits
            // grow. With commands off (the demo roster, live commands on hold) it stays quiet, like the map's strip.
            var hint = commands && !demo ? FootKey(roster.Employees) : string.Empty;
            PresentRoles(roster, commands, hint, culture);
            string note;
            Color color;
            if (_messageKey.Length > 0)
            {
                note = Lookup(_messageKey);
                if (note.Length == 0)
                    note = Lookup(OpsContent.BuildError);
                color = _messageIsError ? MapHudPalette.Warn : MapHudPalette.InkSecondary;
            }
            else
            {
                // Beside the employees the limits have their own place, at the end of their title.
                var limits = hint == OpsContent.StaffLimitHint;
                note = hint.Length == 0 || (limits && TeamOpen) ? string.Empty : Lookup(hint);
                color = limits ? MapHudPalette.InkMuted : MapHudPalette.Cyan;
            }

            _header.Say(Join(headcount, salaries), note, color);

            var confirmFound = false;
            for (var i = 0; _confirmOpen && i < _employees.Length; i++)
                confirmFound |= Visible(_employees[i]) && _employees[i].Id == _confirmId;
            // The employee the question is about is gone (the roster changed): nothing left to ask.
            if (_confirmOpen && !confirmFound)
                CloseFireConfirm();
            if (_confirmOpen)
            {
                _confirmTitle.text = Format(Lookup(OpsContent.StaffFireConfirmTitle), NameOf(_confirmRole), string.Empty);
                _confirmBody.text = Lookup(OpsContent.StaffFireConfirmBody);
                _confirmKeepLabel.text = Lookup(OpsContent.StaffFireConfirmKeep);
                _confirmFireLabel.text = Lookup(OpsContent.StaffFire);
                SetButton(_confirmFire, commands && !_pending);
            }

            Layout();
            return entry.Length > 0 && title.Length > 0 && headcount.Length > 0;
        }

        /// <summary>The employees of the role whose list is open; the list closes by itself when the last one is gone.</summary>
        void PresentTeam(FacilityStaffRoster roster, bool commands, CultureInfo culture)
        {
            var found = false;
            for (var i = 0; TeamOpen && i < roster.Employees.Length; i++)
                found |= roster.Employees[i].Role == _teamRole;
            if (!found)
                _teamRole = string.Empty;

            _teamTitle.text = Lookup(OpsContent.StaffHired);
            _teamHint.text = Lookup(OpsContent.StaffLimitHint);
            for (var i = 0; i < _employees.Length; i++)
            {
                var row = _employees[i];
                var on = TeamOpen && i < roster.Employees.Length && roster.Employees[i].Role == _teamRole;
                Show(row.Rect.gameObject, on);
                row.Id = string.Empty;
                row.Role = string.Empty;
                if (!on)
                    continue;

                var employee = roster.Employees[i];
                row.Id = employee.StaffId;
                row.Role = employee.Role;
                row.TitleText = Format(Lookup(OpsContent.StaffLevel), employee.Level.ToString("N0", culture), string.Empty);
                row.EffectText = Effect(employee.Effects, OpsContent.StaffLoadsPerHour, OpsContent.StaffLoadsPerHour, culture);
                row.PayText = Format(Lookup(OpsContent.StaffPayPerHour), Money(employee.SalaryPerHour, roster, culture), string.Empty);
                SetIcon(row.EffectIcon, EffectIcon(employee.Role, employee.Effects));
                row.ActionLabel.text = Lookup(OpsContent.StaffFire);
                SetButton(row.Action, commands && !_pending);
            }
        }

        void PresentRoles(FacilityStaffRoster roster, bool commands, string hint, CultureInfo culture)
        {
            var pointed = false;
            for (var r = 0; r < _roles.Length; r++)
            {
                var card = _roles[r];
                var on = r < roster.Roles.Length && (!TeamOpen || roster.Roles[r].Role == _teamRole);
                Show(card.Rect.gameObject, on);
                if (!on)
                {
                    card.Role = string.Empty;
                    card.CanAct = false;
                    continue;
                }

                var role = roster.Roles[r];
                card.Role = role.Role;
                card.Hired = role.Hired;
                card.NameText = NameOf(role.Role);
                card.CountText = role.Hired.ToString("N0", culture) + " / " + role.Limit.ToString("N0", culture);
                card.LevelCount = Mathf.Min(role.Options.Length, MaxLevels);
                _chosen.TryGetValue(role.Role, out card.Chosen);
                card.Chosen = Mathf.Clamp(card.Chosen, 0, Mathf.Max(0, card.LevelCount - 1));
                for (var o = 0; o < MaxLevels; o++)
                {
                    var level = card.Levels[o];
                    Show(level.Button.gameObject, o < card.LevelCount && card.LevelCount > 1);
                    if (o >= card.LevelCount)
                        continue;
                    level.Text = Format(Lookup(OpsContent.StaffLevelShort), role.Options[o].Level.ToString("N0", culture), string.Empty);
                    Show(level.Lock.gameObject, IsLocked(role.Options[o]));
                }

                card.CanAct = false;
                card.Locked = false;
                card.TagText = string.Empty;
                if (card.LevelCount == 0)
                {
                    // A role the backend sends without a level to hire: its card has no numbers and nothing to tap.
                    card.EffectText = string.Empty;
                    card.PayText = string.Empty;
                    card.View.Wanted = TeamOpen;
                    card.Hire.Show(Lookup(OpsContent.StaffBlockedLimit), true, false, false);
                    continue;
                }

                var choice = role.Options[card.Chosen];
                card.Option = choice;
                card.EffectText = Effect(choice.Effects, OpsContent.StaffCardPrep, OpsContent.StaffCardRamp, culture);
                card.PayText = Format(Lookup(OpsContent.StaffCardSalary), Money(choice.SalaryPerHour, roster, culture), string.Empty);
                SetIcon(card.EffectIcon, EffectIcon(role.Role, choice.Effects));
                pointed |= PresentVerdict(card, choice, roster, commands, !pointed && Asks(hint, choice.Effects), culture);
            }
        }

        /// <summary>
        /// The backend's verdict on the level a card shows. It can be hired: the button with the price. Refused for now (the
        /// role's limit, not enough money): the button off, with why on it. Not open yet: the price stays, quiet, and the
        /// company level that opens it stands on the card. Returns whether this card took the panel's one amber button.
        /// </summary>
        bool PresentVerdict(RoleCard card, FacilityStaffOption choice, FacilityStaffRoster roster, bool commands, bool wanted, CultureInfo culture)
        {
            var price = Money(choice.HirePrice, roster, culture);
            card.Locked = IsLocked(choice);
            card.CanAct = choice.CanHire && FacilityStaffRoles.BlockedKey(choice.BlockedReason).Length == 0;
            wanted &= card.CanAct && !TeamOpen;
            card.View.Wanted = wanted || TeamOpen;
            string text;
            if (card.CanAct)
                text = Join(Lookup(OpsContent.StaffHire), price);
            else if (choice.BlockedReason == FacilityStaffRoles.BlockedLimit)
                text = Lookup(OpsContent.StaffBlockedLimit);
            else if (choice.BlockedReason == FacilityStaffRoles.BlockedFunds)
                text = Join(Lookup(OpsContent.StaffBlockedFunds), price);
            else
            {
                text = price;
                card.TagText = Format(Lookup(OpsContent.BuildLocked), choice.RequiredLevel.ToString("N0", culture), string.Empty);
            }

            card.View.Show(FacilityPictures.OfRole(card.Role), RoleIcon(card.Role), !card.Locked);
            card.Hire.Show(text, wanted, card.CanAct, commands && !_pending);
            return wanted;
        }

        /// <summary>Not open yet at the company's level (as against full, or too dear for now).</summary>
        static bool IsLocked(FacilityStaffOption option)
        {
            return !option.CanHire && option.BlockedReason != FacilityStaffRoles.BlockedLimit && option.BlockedReason != FacilityStaffRoles.BlockedFunds;
        }

        /// <summary>Whether the hint under the totals asks for someone who does this.</summary>
        static bool Asks(string hint, FacilityStaffEffects effects)
        {
            if (hint == OpsContent.StaffNeedsWorker)
                return effects.PrepLoadsPerHour > 0;
            if (hint == OpsContent.StaffNeedsOperator)
                return effects.RampLoadsPerHour > 0;
            return hint == OpsContent.StaffNeedsBoth && (effects.PrepLoadsPerHour > 0 || effects.RampLoadsPerHour > 0);
        }

        /// <summary>
        /// The foot's quiet line. The backend pays while the player is away only when loads are both prepared and loaded
        /// (OFFLINE_EARNINGS_CONTRACT §4), so a company with one half is told who is missing: a first worker alone earned
        /// nothing and no screen said why (27 Dec). With both, how the limits grow.
        /// </summary>
        internal static string FootKey(FacilityStaffEmployee[] employees)
        {
            var prepares = false;
            var loads = false;
            for (var i = 0; i < employees.Length; i++)
            {
                prepares |= employees[i].Effects.PrepLoadsPerHour > 0;
                loads |= employees[i].Effects.RampLoadsPerHour > 0;
            }

            if (prepares && loads)
                return OpsContent.StaffLimitHint;
            return prepares ? OpsContent.StaffNeedsOperator : loads ? OpsContent.StaffNeedsWorker : OpsContent.StaffNeedsBoth;
        }

        static string Effect(FacilityStaffEffects effects, string prepKey, string rampKey, CultureInfo culture)
        {
            var text = string.Empty;
            if (effects.PrepLoadsPerHour > 0)
                text = Join(text, Format(Lookup(prepKey), effects.PrepLoadsPerHour.ToString("N0", culture), string.Empty));
            if (effects.RampLoadsPerHour > 0)
                text = Join(text, Format(Lookup(rampKey), effects.RampLoadsPerHour.ToString("N0", culture), string.Empty));
            if (effects.OfflineCapBonus)
                text = Join(text, Lookup(OpsContent.StaffEffectManager));
            return text;
        }

        /// <summary>The icon before what a role does: the role's own; time for one that only makes the earnings last longer.</summary>
        static string EffectIcon(string role, FacilityStaffEffects effects)
        {
            return effects.OfflineCapBonus && effects.PrepLoadsPerHour <= 0 && effects.RampLoadsPerHour <= 0 ? UiIcons.Duration : RoleIcon(role);
        }

        /// <summary>The icon on an image; the staff badge for a name the set does not have.</summary>
        static void SetIcon(Image image, string icon)
        {
            var sprite = UiIcons.Get(icon);
            if (sprite == null)
                sprite = UiIcons.Get(UiIcons.Staff);
            image.sprite = sprite;
            image.enabled = sprite != null;
        }

        internal static string RoleIcon(string role)
        {
            switch (role)
            {
                case FacilityStaffRoles.Worker:
                    return UiIcons.StaffWorker;
                case FacilityStaffRoles.Operator:
                    return UiIcons.StaffOperator;
                case FacilityStaffRoles.Manager:
                    return UiIcons.StaffManager;
                default:
                    return UiIcons.Staff;
            }
        }

        static string NameOf(string role)
        {
            var key = FacilityStaffRoles.NameKey(role);
            var text = key.Length > 0 ? Lookup(key) : string.Empty;
            return text.Length > 0 ? text : LocalizedFormatting.Missing;
        }

        static string Money(string minor, FacilityStaffRoster roster, CultureInfo culture)
        {
            return MapDeliveryResult.MoneyText(minor, roster.Currency, roster.Scale, culture);
        }

        static string Join(string a, string b)
        {
            if (string.IsNullOrEmpty(a))
                return b ?? string.Empty;
            if (string.IsNullOrEmpty(b))
                return a;
            return a + " · " + b;
        }

        static string Format(string template, string first, string second)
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
            var u = _unit;
            var scale = m.CanvasScale;
            FitButton(_entry, m.Entry, default);
            FacilityBuildPanel.CentreIconLabel(_entryIcon, _entryLabel, u);
            if (!_screenBuilt)
                return;

            Box(_panel, m.Panel.x / scale, m.Panel.y / scale, m.Panel.width / scale, m.Panel.height / scale);
            _header.Layout(m.Shared, scale);
            for (var i = 0; i < _roles.Length; i++)
            {
                if (Visible(_roles[i]))
                    LayoutRole(_roles[i], m.Card(TeamOpen ? 0 : i));
            }

            Show(_team.gameObject, TeamOpen);
            if (TeamOpen)
                LayoutTeam();
            LayoutEmpty();

            // The dismiss question, in the middle of the cards and as high as its words are.
            var pad = FacilityStaffLayout.ConfirmPadPoints * u;
            var confirmW = m.Confirm.width / scale;
            var buttonsTop = (m.ConfirmKeep.yMax - m.Confirm.y) / scale;
            var bodyH = UiType.Secondary.LineHeight(u);
            Box(_confirmBody.rectTransform, pad, buttonsTop + UiMetrics.GapCards * u, confirmW - pad * 2f, bodyH);
            var titleBottom = buttonsTop + UiMetrics.GapCards * u + bodyH + UiMetrics.GapIcon * u;
            var titleMost = Mathf.Max(0f, m.Confirm.height / scale - titleBottom - pad);
            Box(_confirmTitle.rectTransform, pad, titleBottom, confirmW - pad * 2f, titleMost);
            var titleH = Mathf.Min(titleMost, Mathf.Max(UiType.CardTitleStrong.LineHeight(u), _confirmTitle.preferredHeight));
            Box(_confirmTitle.rectTransform, pad, titleBottom, confirmW - pad * 2f, titleH);
            var question = m.Confirm;
            question.height = Mathf.Min(m.Confirm.height, (titleBottom + titleH + pad) * scale);
            question.center = m.Confirm.center;
            Local(_confirm, question);
            FitButton(_confirmKeep, m.ConfirmKeep, m.Confirm);
            FitButton(_confirmFire, m.ConfirmFire, m.Confirm);
        }

        /// <summary>No roster: one line in the panel's middle and, when the read is over, the button that reads again.</summary>
        void LayoutEmpty()
        {
            var action = _noRoster && !_shownLoading;
            Show(_empty.gameObject, _noRoster);
            Show(_emptyAction.gameObject, action);
            if (!_noRoster)
                return;

            var u = _unit;
            var scale = _metrics.CanvasScale;
            var body = _metrics.Shared.Body;
            var line = UiType.Secondary.LineHeight(u);
            var button = UiMetrics.SecondaryHeight * u;
            var gap = UiMetrics.PanelPad * u;
            var middle = (body.center.y - _metrics.Panel.y) / scale;
            var bottom = middle - (action ? (line + gap + button) * 0.5f - gap - button : line * 0.5f);
            Box(_empty.rectTransform, (body.x - _metrics.Panel.x) / scale, bottom, body.width / scale, line);
            if (!action)
                return;
            var width = Mathf.Max(FacilityStaffLayout.EntryWidthPoints * u, _emptyActionLabel.preferredWidth + UiMetrics.PanelPad * 2f * u);
            Box((RectTransform)_emptyAction.transform, (body.center.x - _metrics.Panel.x) / scale - width * 0.5f, bottom - gap - button, width, button);
            _emptyAction.GetComponent<UiButtonFace>().FitTouch();
        }

        void LayoutRole(RoleCard card, Rect screen)
        {
            var u = _unit;
            Local(card.Rect, screen);
            var width = screen.width / _metrics.CanvasScale / u;
            var tall = screen.height / _metrics.CanvasScale;
            var pad = FacilityStaffLayout.CardPadPoints;
            var right = width - pad;
            card.View.Layout(width, FacilityStaffLayout.PicturePoints, false, FadeFrom);

            // How many work here of the limit; it opens their list, and the turned mark closes it again.
            var tap = card.Hired > 0;
            var icon = UiMetrics.IconInline;
            var gap = UiMetrics.GapIcon;
            var words = MapTextFit.Width(card.CountLabel, card.CountText) / u + 1f;
            var chip = BadgeInsetPoints * 2f + icon + gap + words + (tap ? icon : 0f);
            var chipH = FacilityStaffLayout.CountPoints;
            var chipX = width - FacilityStaffLayout.CountTopPoints - chip;
            var touchW = Mathf.Max(FacilityStaffLayout.TouchPoints, chip + FacilityStaffLayout.CountTopPoints);
            var touch = FacilityStaffLayout.TouchPoints;
            FacilityPictureCard.Put((RectTransform)card.Count.transform, tall, width - touchW, 0f, touchW, touch, u);
            FacilityPictureCard.Put(card.CountPlate.rectTransform, touch * u, touchW - FacilityStaffLayout.CountTopPoints - chip, FacilityStaffLayout.CountTopPoints, chip, chipH, u);
            FacilityPictureCard.Put(card.CountIcon.rectTransform, chipH * u, BadgeInsetPoints, (chipH - icon) * 0.5f, icon, icon, u);
            FacilityPictureCard.Put(card.CountLabel.rectTransform, chipH * u, BadgeInsetPoints + icon + gap, 0f, words, chipH, u);
            card.CountLabel.text = card.CountText;
            card.Count.interactable = tap;
            Show(card.CountArrow.gameObject, tap);
            Centre(card.CountArrow.rectTransform, (chip - BadgeInsetPoints + 2f - icon * 0.5f) * u, chipH * 0.5f * u, icon * u);
            card.CountArrow.rectTransform.localScale = new Vector3(TeamOpen ? -1f : 1f, 1f, 1f);

            FacilityPictureCard.Put(card.Name.rectTransform, tall, pad, FacilityStaffLayout.NameTopPoints, right - pad, FacilityStaffLayout.NamePoints, u);
            Fit(card.Name, card.NameText, UiType.CardTitleStrong);
            var row = FacilityStaffLayout.LinePoints;
            IconLine(card.EffectIcon, card.Effect, card.EffectText, tall, pad, FacilityStaffLayout.LinesTopPoints, right, row);
            IconLine(card.PayIcon, card.Pay, card.PayText, tall, pad, FacilityStaffLayout.LinesTopPoints + row, right, row);

            LayoutLevels(card, tall, pad, right - pad);
            LayoutLock(card, tall, pad, right, chipX);
            card.Hire.Layout(pad, FacilityStaffLayout.ButtonBottomPoints, right - pad);
        }

        /// <summary>The levels on one dark track, the shown one lit; one that is not open yet is cyan with a lock and can be looked at.</summary>
        void LayoutLevels(RoleCard card, float tall, float left, float width)
        {
            var u = _unit;
            var top = FacilityStaffLayout.LevelsTopPoints;
            var height = FacilityStaffLayout.LevelsPoints;
            var on = card.LevelCount > 1;
            Show(card.Track.gameObject, on);
            if (!on)
                return;

            FacilityPictureCard.Put(card.Track.rectTransform, tall, left, top, width, height, u);
            var each = width / card.LevelCount;
            // A finger needs 44 points: the touch area reaches up over the lines, which take no taps.
            var touch = FacilityStaffLayout.TouchPoints;
            for (var i = 0; i < card.LevelCount; i++)
            {
                var level = card.Levels[i];
                FacilityPictureCard.Put((RectTransform)level.Button.transform, tall, left + each * i, top + height - touch, each, touch, u);
                var plateW = each - LevelTrackInset * 2f;
                var plateH = height - LevelTrackInset * 2f;
                Centre(level.Plate.rectTransform, each * 0.5f * u, height * 0.5f * u, plateW * u, plateH * u);
                Show(level.Plate.gameObject, i == card.Chosen);
                var locked = level.Lock.gameObject.activeSelf;
                level.Label.color = locked ? MapHudPalette.Cyan : i == card.Chosen ? MapHudPalette.Ink : MapHudPalette.InkSecondary;
                var icon = UiMetrics.IconInline;
                var before = locked ? icon + 2f : 0f;
                var words = Mathf.Min(plateW - before, MapTextFit.Width(level.Label, level.Text) / u + 1f);
                var x = (each - before - words) * 0.5f;
                Box(level.Lock.rectTransform, x * u, (height - icon) * 0.5f * u, icon * u, icon * u);
                Box(level.Label.rectTransform, (x + before) * u, 0f, words * u, height * u);
                level.Label.text = level.Text;
            }
        }

        /// <summary>
        /// The company level that opens what the card shows: in the levels' place for a role with one level, on the picture
        /// over the name while the player looks at a further one.
        /// </summary>
        void LayoutLock(RoleCard card, float tall, float left, float right, float chipX)
        {
            var u = _unit;
            var on = card.TagText.Length > 0;
            var picture = on && card.LevelCount > 1;
            Show(card.Tag.gameObject, on);
            Show(card.TagPlate.gameObject, picture);
            if (!on)
            {
                card.LevelTag.Hide();
                return;
            }

            if (!picture)
            {
                card.LevelTag.Place(card.TagText, left * u, FacilityStaffLayout.LevelsTopPoints * u, FacilityStaffLayout.LevelsPoints * u, (right - left) * u, u);
                return;
            }

            var x = FacilityStaffLayout.CountTopPoints;
            var width = card.LevelTag.Place(card.TagText, x * u, FacilityStaffLayout.CountTopPoints * u, FacilityStaffLayout.CountPoints * u, (chipX - UiMetrics.GapIcon - x) * u, u) / u;
            FacilityPictureCard.Put(card.TagPlate.rectTransform, tall, x, FacilityStaffLayout.CountTopPoints + (FacilityStaffLayout.CountPoints - UiMetrics.BadgeHeight) * 0.5f, width, UiMetrics.BadgeHeight, u);
        }

        /// <summary>An icon and one line after it, on a card <paramref name="tall"/> units high.</summary>
        void IconLine(Image image, Text label, string text, float tall, float x, float top, float right, float height)
        {
            var u = _unit;
            var icon = UiMetrics.IconInline;
            Show(image.gameObject, text.Length > 0);
            FacilityPictureCard.Put(image.rectTransform, tall, x, top + (height - icon) * 0.5f, icon, icon, u);
            var left = x + icon + UiMetrics.GapCards;
            FacilityPictureCard.Put(label.rectTransform, tall, left, top, right - left, height, u);
            Fit(label, text, UiType.Secondary);
        }

        /// <summary>One line at its own size, a little smaller where the room is short, cut only when even that is too long.</summary>
        void Fit(Text label, string text, UiTextStyle style)
        {
            MapTextFit.Line(label, text, style.FontSize(_unit), Mathf.RoundToInt(UiType.MinPoints * _unit));
            label.verticalOverflow = VerticalWrapMode.Overflow;
        }

        /// <summary>The employees of one role: their title with the way back and how the limits grow, then a row each.</summary>
        void LayoutTeam()
        {
            var m = _metrics;
            var u = _unit;
            var scale = m.CanvasScale;
            Local(_team, m.Team);
            var width = m.Team.width / scale;
            var height = m.Team.height / scale;
            var titleH = m.TeamTitle.height / scale;
            var icon = UiMetrics.IconRow * u;
            var gap = UiMetrics.GapIcon * u;
            var words = MapTextFit.Width(_teamTitle, _teamTitle.text) + 1f;
            // The way back takes a finger: 44 points high, up into the header's empty foot.
            var touch = FacilityStaffLayout.TouchPoints * u;
            var back = Mathf.Max(touch, icon + gap + words + gap);
            Box((RectTransform)_teamBack.transform, 0f, height - titleH, back, touch);
            Centre(_teamArrow.rectTransform, icon * 0.5f, titleH * 0.5f, icon);
            _teamArrow.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            Box(_teamTitle.rectTransform, icon + gap, 0f, words, titleH);
            var hintX = back + UiMetrics.Edge * u;
            Box(_teamHint.rectTransform, hintX, height - titleH, width - hintX, titleH);
            FacilityBuildPanel.ClipLine(_teamHint);

            Box(_viewport, 0f, 0f, width, m.List.height / scale);
            _viewHeight = m.List.height / scale;

            // The columns are as wide as their widest word; what one does takes the room that is left.
            var level = 0f;
            var pay = 0f;
            for (var i = 0; i < _employees.Length; i++)
            {
                if (!Visible(_employees[i]))
                    continue;
                level = Mathf.Max(level, MapTextFit.Width(_employees[i].Title, _employees[i].TitleText) + 1f);
                pay = Mathf.Max(pay, Width(_employees[i].Pay, _employees[i].PayText, UiType.Secondary) + 1f);
            }

            var rowH = FacilityStaffLayout.RowPoints * u;
            var y = 0f;
            for (var i = 0; i < _employees.Length; i++)
            {
                if (!Visible(_employees[i]))
                    continue;

                LayoutEmployee(_employees[i], width, y, rowH, level, pay);
                y += rowH + FacilityStaffLayout.RowGapPoints * u;
            }

            var total = Mathf.Max(0f, y - FacilityStaffLayout.RowGapPoints * u);
            _content.sizeDelta = new Vector2(0f, total);
            var scrolls = total > _viewHeight + 1f;
            _scroll.vertical = scrolls;
            if (!scrolls)
                _content.anchoredPosition = Vector2.zero;
            ApplyFade();
        }

        void LayoutEmployee(Row row, float width, float y, float height, float level, float pay)
        {
            var u = _unit;
            TopLeft(row.Rect, 0f, y, width, height);
            var pad = UiMetrics.PanelPad * u;
            var gap = UiMetrics.GapCards * u;
            var icon = UiMetrics.IconInline * u;
            var buttonW = FacilityStaffLayout.ButtonWidthPoints * u;
            var action = (RectTransform)row.Action.transform;
            action.anchorMin = Vector2.zero;
            action.anchorMax = Vector2.zero;
            action.pivot = new Vector2(0.5f, 0.5f);
            action.sizeDelta = new Vector2(buttonW, UiMetrics.SecondaryHeight * u);
            action.anchoredPosition = new Vector2(width - gap - buttonW * 0.5f, height * 0.5f);
            row.Face.FitTouch();

            var x = pad + UiMetrics.IconRow * u + UiMetrics.Edge * u;
            Box(row.Title.rectTransform, x, 0f, level, height);
            row.Title.text = row.TitleText;
            x += level + pad * 1.5f;
            var payX = width - gap - buttonW - pad - pay;
            Box(row.PayIcon.rectTransform, payX - gap - icon, (height - icon) * 0.5f, icon, icon);
            Box(row.Pay.rectTransform, payX, 0f, pay, height);
            Fit(row.Pay, row.PayText, UiType.Secondary);
            Box(row.EffectIcon.rectTransform, x, (height - icon) * 0.5f, icon, icon);
            x += icon + gap;
            var room = payX - gap - icon - pad - x;
            Box(row.Effect.rectTransform, x, 0f, room, height);
            if (Width(row.Effect, row.EffectText, UiType.Secondary) <= room)
                Fit(row.Effect, row.EffectText, UiType.Secondary);
            else
                MapTextFit.Words(row.Effect, row.EffectText, UiType.Label.FontSize(u), UiType.Label.FontSize(u));
        }

        static float Width(Text label, string text, UiTextStyle style, float unit)
        {
            label.fontSize = style.FontSize(unit);
            return MapTextFit.Width(label, text);
        }

        float Width(Text label, string text, UiTextStyle style)
        {
            return Width(label, text, style, _unit);
        }

        /// <summary>
        /// The fades along the list's edges: at the bottom as long as what is still to scroll to, at the top as long
        /// as what has scrolled away, each at most <see cref="FacilityStaffLayout.ListFadePoints"/>; so a list at
        /// rest starts sharp and whole, and its last card ends whole. The soft mask keeps one softness while the
        /// list scrolls; an edge that should fade less is pushed out of the window, where the hard mask cuts.
        /// Written only when a whole number changes.
        /// </summary>
        void ApplyFade()
        {
            if (_listMask == null)
                return;

            var full = FacilityStaffLayout.ListFadePoints * _unit;
            var scrolled = Mathf.Max(0f, _content.anchoredPosition.y);
            var left = Mathf.Max(0f, _content.sizeDelta.y - _viewHeight - scrolled);
            // A rect mask fades over half its softness.
            var softness = _scroll.vertical ? Mathf.RoundToInt(full * 2f) : 0;
            var top = _scroll.vertical ? Mathf.RoundToInt(full - Mathf.Min(full, scrolled)) : 0;
            var bottom = _scroll.vertical ? Mathf.RoundToInt(full - Mathf.Min(full, left)) : 0;
            if (softness == _listSoftness && top == _listTop && bottom == _listBottom)
                return;

            _listSoftness = softness;
            _listTop = top;
            _listBottom = bottom;
            _listMask.softness = new Vector2Int(0, softness);
            _listMask.padding = new Vector4(0f, -bottom, 0f, -top);
        }

        void OnScrolled(Vector2 position)
        {
            ApplyFade();
        }

        void ScrollToTop()
        {
            if (_content == null)
                return;

            _content.anchoredPosition = Vector2.zero;
            _scroll.velocity = Vector2.zero;
            ApplyFade();
        }

        // ---- Build ----

        void Build()
        {
            if (_built)
                return;

            _built = true;
            if (_unit <= 0f)
                _unit = FacilityBuildPanel.ScreenUnit();
            _builtUnit = _unit;
            var root = (RectTransform)transform;

            _entry = UiButtons.Secondary(root, EntryName, _unit);
            FacilityBuildPanel.AddIconLabel(_entry, UiIcons.Staff, _unit, out _entryIcon, out _entryLabel);
            _entry.onClick.AddListener(() => Open());
            _entry.gameObject.SetActive(false);
            if (!MakesScreenOnDemand)
                EnsureScreen();
        }

        /// <summary>
        /// The button kit takes its sizes when a button is made, so everything is made again when the screen's
        /// scale changes (a resize; never during play on a phone). What the panel shows is kept.
        /// </summary>
        void Rebuild()
        {
            var screen = _screenBuilt;
            for (var i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i).gameObject;
                if (Application.isPlaying)
                {
                    child.transform.SetParent(null, false);
                    Destroy(child);
                }
                else
                {
                    DestroyImmediate(child);
                }
            }

            for (var i = 0; i < _employees.Length; i++)
                _employees[i] = null;
            for (var i = 0; i < _roles.Length; i++)
                _roles[i] = null;
            _built = false;
            _screenBuilt = false;
            _listMask = null;
            _listSoftness = -1;
            _shown = null;
            _dirty = true;
            Build();
            if (screen)
                EnsureScreen();
        }

        /// <summary>Makes the panel (once): the glass, the header, a card per role, the list of employees, the dismiss question; all hidden.</summary>
        void EnsureScreen()
        {
            if (_screenBuilt || !_built)
                return;

            _screenBuilt = true;
            var root = (RectTransform)transform;
            var u = _unit;

            // The glass takes touches, so the facility does not pan under the panel; beside it the facility stays live.
            _panel = UiGlass.Panel(root, ScreenName, u, UiMetrics.RadiusPanel, out var panelFill);
            panelFill.color = PanelGlass;
            _header = new FacilityPanelHeader(_panel, true, u);
            _header.Close.onClick.AddListener(() => Close());
            _header.BuildTab.onClick.AddListener(() => BuildAsked?.Invoke());
            _header.StaffTab.onClick.AddListener(() => CloseTeam());

            for (var i = 0; i < _roles.Length; i++)
                _roles[i] = MakeRole(i, u);
            MakeTeam(u);

            _empty = Label(_panel, "Empty", UiType.Secondary, u);
            _empty.alignment = TextAnchor.MiddleCenter;
            _empty.gameObject.SetActive(false);
            _emptyAction = UiButtons.Secondary(_panel, "EmptyAction", u);
            _emptyActionLabel = _emptyAction.GetComponent<UiButtonFace>().Label;
            _emptyAction.onClick.AddListener(ReadAgain);
            _emptyAction.gameObject.SetActive(false);

            // The dismiss question: a veil over the panel, then the question on its own glass.
            _veil = UiGlass.Plate(_panel, "ConfirmVeil", MapHudPalette.Veil, UiMetrics.RadiusPanel, u, true);
            _confirm = UiGlass.Panel(_panel, ConfirmName, u, UiMetrics.RadiusCard, out _);
            // Nothing of the list shows through the question.
            var back = MapHudPalette.Glass;
            back.a = 1f;
            UiGlass.Plate(_confirm, "Back", back, UiMetrics.RadiusCard, u, false).transform.SetSiblingIndex(1);
            _confirmTitle = Label(_confirm, "Title", UiType.CardTitleStrong, u);
            _confirmTitle.horizontalOverflow = HorizontalWrapMode.Wrap;
            _confirmTitle.verticalOverflow = VerticalWrapMode.Truncate;
            _confirmTitle.alignment = TextAnchor.LowerLeft;
            _confirmBody = Label(_confirm, "Body", UiType.Secondary, u);
            _confirmKeep = UiButtons.Secondary(_confirm, "Keep", u);
            _confirmKeepLabel = _confirmKeep.GetComponent<UiButtonFace>().Label;
            _confirmKeep.onClick.AddListener(() => CloseFireConfirm());
            _confirmFire = UiButtons.Secondary(_confirm, "Fire", u, true);
            _confirmFireLabel = _confirmFire.GetComponent<UiButtonFace>().Label;
            _confirmFire.onClick.AddListener(() => ConfirmFire());

            _panel.gameObject.SetActive(false);
            _veil.gameObject.SetActive(false);
            _confirm.gameObject.SetActive(false);
            // Opening fades the panel in (Effects quality Low: at once). Added while hidden: making it is not opening it.
            _fade = UiPanelFade.Attach(_panel.gameObject);
            // Written and laid out by the next refresh.
            _dirty = true;
        }

        RoleCard MakeRole(int index, float unit)
        {
            var card = new RoleCard { View = new FacilityPictureCard(_panel, "Role" + index, unit) };
            card.Rect = card.View.Rect;
            card.Name = Label(card.Rect, "Name", UiType.CardTitleStrong, unit);
            var shade = card.Name.gameObject.AddComponent<Shadow>();
            shade.effectColor = new Color(0.043f, 0.086f, 0.133f, 0.9f);
            shade.effectDistance = new Vector2(0f, -unit);

            var hit = OverlayWidgets.Image(card.Rect, "Count", OverlayWidgets.Clear, false, true);
            card.Count = Tap(hit, () => TapCount(index));
            card.CountPlate = FacilityPictureCard.Plate(hit.transform, "Plate", unit);
            card.CountIcon = UiGlass.Icon(card.CountPlate.transform, "Icon", UiIcons.Team, UiMetrics.IconInline, MapHudPalette.Cyan, unit);
            card.CountLabel = Label(card.CountPlate.transform, "Label", UiType.BadgeStrong, unit);
            card.CountArrow = UiGlass.Icon(card.CountPlate.transform, "Arrow", UiIcons.StepNext, UiMetrics.IconInline, MapHudPalette.InkSecondary, unit);

            card.EffectIcon = UiGlass.Icon(card.Rect, "EffectIcon", UiIcons.Staff, UiMetrics.IconInline, MapHudPalette.Cyan, unit);
            card.Effect = Label(card.Rect, "Effect", UiType.Secondary, unit);
            card.PayIcon = UiGlass.Icon(card.Rect, "PayIcon", UiIcons.Toll, UiMetrics.IconInline, MapHudPalette.InkSecondary, unit);
            card.Pay = Label(card.Rect, "Pay", UiType.Secondary, unit);

            card.Track = OverlayWidgets.Image(card.Rect, "LevelTrack", MapHudPalette.Well, false, false);
            UiShapes.Round(card.Track, UiShapes.Fill(), UiMetrics.RadiusIconButton * unit);
            for (var i = 0; i < MaxLevels; i++)
                card.Levels[i] = MakeLevel(card.Rect, index, i, unit);

            card.TagPlate = FacilityPictureCard.Plate(card.Rect, "TagPlate", unit);
            card.Tag = Label(card.Rect, "Tag", UiType.Label, unit);
            card.LevelTag = UiLevelTag.For(card.Tag);
            card.Hire = new FacilityPriceButton(card.Rect, "Hire", unit, () => Hire(index));
            card.Rect.gameObject.SetActive(false);
            return card;
        }

        Level MakeLevel(Transform parent, int role, int index, float unit)
        {
            var level = new Level();
            var hit = OverlayWidgets.Image(parent, "Level" + index, OverlayWidgets.Clear, false, true);
            level.Button = Tap(hit, () => SelectLevel(role, index));
            var plate = MapHudPalette.CardGlass;
            plate.a = 1f;
            level.Plate = OverlayWidgets.Image(hit.transform, "Plate", Color.Lerp(plate, MapHudPalette.Ice, 0.08f), false, false);
            UiShapes.Round(level.Plate, UiShapes.Fill(), (UiMetrics.RadiusIconButton - LevelTrackInset) * unit);
            level.Lock = UiGlass.Icon(hit.transform, "Lock", UiIcons.Lock, UiMetrics.IconInline, MapHudPalette.Cyan, unit);
            level.Label = Label(hit.transform, "Label", UiType.BadgeStrong, unit);
            hit.gameObject.SetActive(false);
            return level;
        }

        static Button Tap(Image hit, UnityEngine.Events.UnityAction onTap)
        {
            var button = hit.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = hit;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(onTap);
            UiPressFeel.Add(button).Shrink(UiFeel.SoftPressScale);
            return button;
        }

        void TapCount(int role)
        {
            if (!CloseTeam())
                OpenTeam(role);
        }

        void MakeTeam(float u)
        {
            _team = OverlayWidgets.Node(_panel, "Team");
            var hit = OverlayWidgets.Image(_team, "Back", OverlayWidgets.Clear, false, true);
            _teamBack = Tap(hit, () => CloseTeam());
            _teamArrow = UiGlass.Icon(hit.transform, "Arrow", UiIcons.StepNext, UiMetrics.IconRow, MapHudPalette.Cyan, u);
            _teamTitle = Label(hit.transform, "Title", UiType.CardTitleStrong, u);
            _teamHint = Label(_team, "Hint", UiType.Label, u);
            _teamHint.alignment = TextAnchor.MiddleRight;

            // The list: a hard mask with the window's own edges (its picture is never drawn) and a soft one for
            // the fade along the lower edge, as in the map's city panel.
            _viewport = OverlayWidgets.Node(_team, "Viewport");
            var window = _viewport.gameObject.AddComponent<Image>();
            window.color = Color.white;
            window.raycastTarget = true;
            _viewport.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            _listMask = _viewport.gameObject.AddComponent<RectMask2D>();
            _content = OverlayWidgets.Node(_viewport, "Content");
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.anchoredPosition = Vector2.zero;
            _content.sizeDelta = Vector2.zero;
            _scroll = _viewport.gameObject.AddComponent<ScrollRect>();
            _scroll.viewport = _viewport;
            _scroll.content = _content;
            _scroll.horizontal = false;
            _scroll.vertical = false;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 24f;
            _scroll.onValueChanged.AddListener(OnScrolled);
            for (var i = 0; i < _employees.Length; i++)
            {
                var slot = i;
                _employees[i] = MakeEmployee(_content, "Employee" + i, u);
                // Dismissal cannot be taken back: the button asks first.
                _employees[i].Action.onClick.AddListener(() => AskFire(slot));
            }

            _team.gameObject.SetActive(false);
        }

        static Row MakeEmployee(Transform parent, string name, float unit)
        {
            var row = new Row();
            row.Rect = UiGlass.Card(parent, name, unit, out var fill);
            // The list scrolls under a finger that starts on a row.
            fill.raycastTarget = false;
            var person = UiGlass.Icon(row.Rect, "Icon", UiIcons.Driver, UiMetrics.IconRow, MapHudPalette.Cyan, unit);
            var size = UiMetrics.IconRow * unit;
            Box(person.rectTransform, UiMetrics.PanelPad * unit, (FacilityStaffLayout.RowPoints * unit - size) * 0.5f, size, size);
            row.Title = Label(row.Rect, "Title", UiType.CardTitleStrong, unit);
            row.EffectIcon = UiGlass.Icon(row.Rect, "EffectIcon", UiIcons.Staff, UiMetrics.IconInline, MapHudPalette.Cyan, unit);
            row.Effect = Label(row.Rect, "Effect", UiType.Secondary, unit);
            row.PayIcon = UiGlass.Icon(row.Rect, "PayIcon", UiIcons.Toll, UiMetrics.IconInline, MapHudPalette.InkSecondary, unit);
            row.Pay = Label(row.Rect, "Pay", UiType.Secondary, unit);
            // Dismissal is the kit's irreversible secondary button (warning pink text and line).
            row.Action = UiButtons.Secondary(row.Rect, "Action", unit, true);
            row.Face = row.Action.GetComponent<UiButtonFace>();
            row.ActionLabel = row.Face.Label;
            row.Rect.gameObject.SetActive(false);
            return row;
        }

        /// <summary>After a read that brought nothing.</summary>
        void ReadAgain()
        {
            _source?.Refresh();
            _dirty = true;
            Refresh();
        }

        void AskFire(int employeeIndex)
        {
            if (CanSend())
                OpenFireConfirm(employeeIndex);
        }

        static Text Label(Transform parent, string name, UiTextStyle style, float unit)
        {
            var text = UiGlass.Label(parent, name, style, unit);
            text.resizeTextForBestFit = false;
            return text;
        }

        static void SetButton(Button button, bool on)
        {
            var face = button.GetComponent<UiButtonFace>();
            if (on && face.State != UiButtonState.Normal)
                face.Enable();
            else if (!on && face.State != UiButtonState.Disabled)
                face.Disable(null);
        }

        RoleCard At(int role)
        {
            return role >= 0 && role < _roles.Length ? _roles[role] : null;
        }

        string Of(int role, Func<RoleCard, string> pick)
        {
            var card = At(role);
            return Visible(card) ? pick(card) ?? string.Empty : string.Empty;
        }

        static bool Visible(RoleCard card)
        {
            return card != null && card.Rect.gameObject.activeSelf;
        }

        static bool Visible(Row row)
        {
            return row != null && row.Rect.gameObject.activeSelf;
        }

        static string Shown(Text text)
        {
            return text != null && text.gameObject.activeInHierarchy ? text.text : string.Empty;
        }

        static void Show(GameObject item, bool shown)
        {
            if (item != null && item.activeSelf != shown)
                item.SetActive(shown);
        }

        // ---- Placement helpers ----

        /// <summary>
        /// Puts a kit button on the rect the layout gives it. That rect is the touch area (44 pt or more); the
        /// button's plate keeps the kit's own height, centred in it.
        /// </summary>
        void FitButton(Button button, Rect screen, Rect parent)
        {
            var scale = _metrics.CanvasScale;
            var u = _unit;
            var face = button.GetComponent<UiButtonFace>();
            var width = screen.width / scale;
            var height = UiMetrics.SecondaryHeight * u;
            if (face.Kind == UiButtonKind.Icon)
            {
                height = UiMetrics.IconButtonBox * u;
                width = height;
            }

            var rect = (RectTransform)button.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(width, Mathf.Min(height, screen.height / scale));
            rect.anchoredPosition = new Vector2((screen.center.x - parent.x) / scale, (screen.center.y - parent.y) / scale);
            face.FitTouch();
        }

        /// <summary>Places a child of the panel by its screen rect.</summary>
        void Local(RectTransform rect, Rect screen)
        {
            var scale = _metrics.CanvasScale;
            var panel = _metrics.Panel;
            Box(rect, (screen.x - panel.x) / scale, (screen.y - panel.y) / scale, screen.width / scale, screen.height / scale);
        }

        static void Box(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(Mathf.Max(0f, width), Mathf.Max(0f, height));
        }

        /// <summary>A child about its own middle, so it can be turned or pressed in place.</summary>
        static void Centre(RectTransform rect, float x, float y, float size)
        {
            Centre(rect, x, y, size, size);
        }

        static void Centre(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        /// <summary>A fixed-size child measured from its parent's top left.</summary>
        static void TopLeft(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(Mathf.Max(0f, width), Mathf.Max(0f, height));
        }
    }
}
