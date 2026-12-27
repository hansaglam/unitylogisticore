using System;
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
    /// The facility staff panel (personel işe alım), in the facility shell's overlay canvas. A Staff
    /// button (bottom right, left of Build) opens a glass panel on the right edge of the frame, like the map's
    /// city panel; the facility stays in view beside it. From the top: the title with the totals under it
    /// (hired / limit, salaries per hour), two tabs, the list and a note line. "Your staff" lists the hired
    /// staff as cards (role icon, role and level, salary and effect, and a small Dismiss button that asks before
    /// it sends); "Hire" lists the options per role with the backend's limit, price, salary, effect and verdict:
    /// a Hire button, or a lock with the condition that opens it. It reads an
    /// <see cref="IFacilityStaffSource"/>; every number is the source's. Hire and Dismiss send one intent each
    /// and are never retried; without a session (the demo) they are drawn off with a note, as live commands stay
    /// on hold. Texts are rewritten only when the roster, the locale or the layout changes; the roster is read
    /// again every <see cref="RefreshSeconds"/> while open.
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

        const float CardPadPoints = 10f;
        const float CardTopPoints = 6f;
        const float TabTrackPoints = 32f;
        const float TabInsetPoints = 2f;
        const float BadgePadPoints = 6f;
        const float ReasonPoints = 18f;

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

        sealed class Row
        {
            public RectTransform Rect;
            public Image Icon;
            public Text Title;
            public Text Tag;
            public Image TagIcon;
            public Text Line1;
            public Text Line2;
            public Text Line3;
            public Button Action;
            public UiButtonFace Face;
            public Text ActionLabel;
            public string Reason = string.Empty;
            public string Pay = string.Empty;
            public string IconRole;
            public string Id = string.Empty;
            public string Role = string.Empty;
            public int Level;
            public bool CanAct;
        }

        IFacilityStaffSource _source;

        Button _entry;
        Text _entryLabel;
        Image _entryIcon;
        RectTransform _panel;
        Text _title;
        Image _demoPlate;
        Text _demo;
        Button _close;
        Text _summary;
        Text _note;
        Image _noteRule;
        RectTransform _tabs;
        Button _tabHired;
        Button _tabHire;
        Image _tabHiredPlate;
        Image _tabHirePlate;
        Text _tabHiredLabel;
        Text _tabHireLabel;
        RectTransform _viewport;
        RectTransform _content;
        ScrollRect _scroll;
        RectMask2D _listMask;
        RectTransform _hiredGroup;
        RectTransform _hireGroup;
        Text _hiredTitle;
        Text _hireTitle;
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
        readonly Row[] _employees = new Row[MaxEmployees];
        readonly Row[] _roles = new Row[MaxRoles];
        readonly Row[] _options = new Row[MaxRoles * MaxLevels];

        FacilityStaffLayout.Metrics _metrics;
        float _unit;
        float _builtUnit;
        float _screenWidth;
        float _screenHeight;
        Rect _safeArea;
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
        bool _tabbed = true;
        bool _noteShown;
        bool _showHire;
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
        public bool IsOpen => _open;
        public bool Pending => _pending;
        public bool EntryVisible => _entry != null && _entry.gameObject.activeSelf;
        public Button EntryButton => _entry;
        public Button CloseButton => WithScreen()._close;
        public FacilityStaffLayout.Metrics Metrics => _metrics;
        public string TitleText => Shown(_title);
        public string DemoText => Shown(_demo);
        public string SummaryText => Shown(_summary);
        public string NoteText => Shown(_note);
        public string EmptyText => Shown(_empty);
        public string EntryText => Shown(_entryLabel);

        /// <summary>The key of the note line: the hold note, a result, or an error messageKey.</summary>
        public string MessageKey => _messageKey;

        /// <summary>True while the "Hire" tab is the one shown; false for "Your staff".</summary>
        public bool HireTabSelected => _showHire;
        public Button HiredTab => WithScreen()._tabHired;
        public Button HireTab => WithScreen()._tabHire;

        /// <summary>True while the panel asks whether to dismiss an employee.</summary>
        public bool FireConfirmOpen => _confirmOpen;
        public string FireConfirmTitle => Shown(_confirmTitle);
        public Button FireConfirmKeepButton => WithScreen()._confirmKeep;
        public Button FireConfirmButton => WithScreen()._confirmFire;

        public int EmployeeRows => CountShown(_employees);
        public int RoleRows => CountShown(_roles);
        public int OptionRows => CountShown(_options);

        public string EmployeeText(int index) => RowText(_employees, index);

        /// <summary>The sprite on an employee card's role icon (tests: each role has its own).</summary>
        internal Sprite EmployeeIcon(int index) => index >= 0 && index < _employees.Length && _employees[index].Icon != null ? _employees[index].Icon.sprite : null;
        public string RoleText(int index) => RowText(_roles, index);
        public string OptionText(int index) => RowText(_options, index);

        /// <summary>What an option's right-hand side says: the Hire button's label, or the lock's condition.</summary>
        public string OptionActionText(int index)
        {
            if (index < 0 || index >= _options.Length || !Visible(_options[index]))
                return string.Empty;

            var row = _options[index];
            return row.Action.gameObject.activeSelf ? row.ActionLabel.text : row.Tag.text;
        }

        /// <summary>The reason under an option's Hire button while the backend refuses it (limit, funds).</summary>
        public string OptionReasonText(int index) => index >= 0 && index < _options.Length && Visible(_options[index]) ? _options[index].Reason : string.Empty;

        /// <summary>True while the option shows a lock and its condition instead of a button.</summary>
        public bool OptionLocked(int index) => index >= 0 && index < _options.Length && Visible(_options[index]) && !_options[index].Action.gameObject.activeSelf;
        public bool OptionInteractable(int index) => index >= 0 && index < _options.Length && Visible(_options[index]) && Usable(_options[index]);
        public Button OptionButton(int index) => index >= 0 && index < _options.Length ? WithScreen()._options[index].Action : null;
        public bool EmployeeInteractable(int index) => index >= 0 && index < _employees.Length && Visible(_employees[index]) && Usable(_employees[index]);
        public Button EmployeeButton(int index) => index >= 0 && index < _employees.Length ? WithScreen()._employees[index].Action : null;

        /// <summary>Every text the panel draws, for the minimum-size and no-key checks (the panel is made for it).</summary>
        public Text[] Texts => WithScreen().GetComponentsInChildren<Text>(true);

        internal Button EmptyAction => WithScreen()._emptyAction;
        internal RectTransform PanelRect => WithScreen()._panel;
        internal RectTransform EntryRect => _entry != null ? (RectTransform)_entry.transform : null;
        internal RectTransform OptionRect(int index) => index >= 0 && index < _options.Length ? WithScreen()._options[index].Rect : null;
        internal RectTransform OptionActionRect(int index) => index >= 0 && index < _options.Length ? (RectTransform)WithScreen()._options[index].Action.transform : null;
        internal RectTransform EmployeeRect(int index) => index >= 0 && index < _employees.Length ? WithScreen()._employees[index].Rect : null;
        internal RectTransform ListViewport => WithScreen()._viewport;
        internal RectMask2D ListMask => WithScreen()._listMask;
        internal ScrollRect HireScroll => WithScreen()._scroll;
        internal ScrollRect HiredScroll => WithScreen()._scroll;

        /// <summary>
        /// True (the default): two tabs share the list. False: one list, the hired staff and then the hire options,
        /// each under its own title.
        /// </summary>
        internal bool Tabbed
        {
            get => _tabbed;
            set
            {
                if (_tabbed == value)
                    return;

                _tabbed = value;
                if (_placed)
                    Apply(_screenWidth, _screenHeight, _safeArea);
            }
        }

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
            if (_open || _source == null)
                return false;

            EnsureScreen();
            _open = true;
            _showHire = false;
            _source.Refresh();
            _clock = 0f;
            _dirty = true;
            ApplyVisibility();
            Refresh();
            ScrollToTop();
            return true;
        }

        public bool Close()
        {
            if (!_open)
                return false;

            _open = false;
            CloseFireConfirm();
            if (!_pending)
                _messageKey = string.Empty;
            ApplyVisibility();
            return true;
        }

        /// <summary>Shows "Your staff" (false) or "Hire" (true); the list starts from its top.</summary>
        public void SelectTab(bool hire)
        {
            if (_showHire == hire)
                return;

            _showHire = hire;
            if (!_screenBuilt)
                return;

            Layout();
            ScrollToTop();
        }

        /// <summary>
        /// Sends one hire intent for an option row; false when it cannot be sent (no commands, a reply
        /// pending, the backend says it cannot be hired). Never retried.
        /// </summary>
        public bool Hire(int optionIndex)
        {
            if (!CanSend() || optionIndex < 0 || optionIndex >= _options.Length)
                return false;

            var row = _options[optionIndex];
            if (!Visible(row) || !row.CanAct)
                return false;

            _pending = true;
            _messageKey = OpsContent.StaffBusy;
            _messageIsError = false;
            _dirty = true;
            Refresh();
            _source.Hire(row.Role, row.Level, OnResult);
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
            _screenWidth = screenWidth;
            _screenHeight = screenHeight;
            _safeArea = safeArea;
            _metrics = FacilityStaffLayout.Evaluate(screenWidth, screenHeight, safeArea, _tabbed, _noteShown);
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
            _title.text = title;
            var demo = _source != null && _source.IsDemo;
            _demo.text = demo ? Lookup(OpsContent.FacilityDemo) : string.Empty;
            Show(_demoPlate.gameObject, demo && _demo.text.Length > 0);
            var commands = _source != null && _source.CommandsAvailable;
            _hiredTitle.text = Lookup(OpsContent.StaffHired);
            _hireTitle.text = Lookup(OpsContent.StaffHireTitle);
            _tabHiredLabel.text = _hiredTitle.text;
            _tabHireLabel.text = _hireTitle.text;

            _noRoster = roster == null;
            if (roster == null)
            {
                _summary.text = string.Empty;
                HideRows(_employees);
                HideRows(_roles);
                HideRows(_options);
                // Still reading says so in the list; a read that brought nothing offers to read again.
                _empty.text = _shownLoading ? Lookup(OpsContent.StaffLoading) : string.Empty;
                Show(_empty.gameObject, _shownLoading);
                _emptyActionLabel.text = Lookup(OpsContent.SetupRetry);
                Show(_emptyAction.gameObject, !_shownLoading);
                // No roster to show: the one moment the foot speaks without a command result.
                _note.text = _shownLoading ? string.Empty : Lookup(OpsContent.StaffUnavailable);
                _note.color = MapHudPalette.Warn;
                CloseFireConfirm();
                FitNote();
                Layout();
                return entry.Length > 0;
            }

            var headcount = Format(Lookup(OpsContent.StaffHeadcount), roster.TotalHired.ToString("N0", culture), roster.MaxStaffTotal.ToString("N0", culture));
            var salaries = Format(Lookup(OpsContent.StaffSalaries), Money(roster.SalaryPerHour, roster, culture), string.Empty);
            _summary.text = Join(headcount, salaries);

            var fire = Lookup(OpsContent.StaffFire);
            var shownEmployees = 0;
            var confirmFound = false;
            for (var i = 0; i < _employees.Length; i++)
            {
                var row = _employees[i];
                if (i >= roster.Employees.Length)
                {
                    SetRow(row, false);
                    continue;
                }

                var employee = roster.Employees[i];
                SetRow(row, true);
                row.Id = employee.StaffId;
                row.Role = employee.Role;
                row.Title.text = RoleName(employee.Role);
                SetRoleIcon(row, employee.Role);
                row.Tag.text = Format(Lookup(OpsContent.StaffLevel), employee.Level.ToString("N0", culture), string.Empty);
                row.Pay = Format(Lookup(OpsContent.StaffSalary), Money(employee.SalaryPerHour, roster, culture), string.Empty);
                row.Line1.text = row.Pay;
                row.Line2.text = Effect(employee.Effects, culture);
                row.ActionLabel.text = fire;
                row.CanAct = true;
                SetAction(row, commands && !_pending, null);
                confirmFound |= _confirmOpen && row.Id == _confirmId;
                shownEmployees++;
            }

            _empty.text = shownEmployees == 0 ? Lookup(OpsContent.StaffNone) : string.Empty;
            Show(_empty.gameObject, shownEmployees == 0);
            var hire = Lookup(OpsContent.StaffHire);
            _emptyActionLabel.text = hire;
            Show(_emptyAction.gameObject, shownEmployees == 0 && _tabbed);
            var option = 0;
            for (var r = 0; r < _roles.Length; r++)
            {
                var header = _roles[r];
                if (r >= roster.Roles.Length)
                {
                    SetRow(header, false);
                    continue;
                }

                var role = roster.Roles[r];
                SetRow(header, true);
                header.Role = role.Role;
                header.Title.text = RoleName(role.Role);
                SetRoleIcon(header, role.Role);
                header.Tag.text = Format(Lookup(OpsContent.StaffRoleCount), role.Hired.ToString("N0", culture), role.Limit.ToString("N0", culture));
                for (var o = 0; o < role.Options.Length && o < MaxLevels && option < _options.Length; o++)
                {
                    var choice = role.Options[o];
                    var row = _options[option++];
                    SetRow(row, true);
                    row.Role = role.Role;
                    row.Level = choice.Level;
                    row.Title.text = Format(Lookup(OpsContent.StaffLevel), choice.Level.ToString("N0", culture), string.Empty);
                    // The cost is a cost, not a reward: text colours, never amber.
                    row.Line1.text = Format(Lookup(OpsContent.StaffHirePrice), Money(choice.HirePrice, roster, culture), string.Empty);
                    row.Line2.text = Format(Lookup(OpsContent.StaffSalary), Money(choice.SalaryPerHour, roster, culture), string.Empty);
                    row.Line3.text = Effect(choice.Effects, culture);
                    PresentVerdict(row, choice, hire, commands, culture);
                }
            }

            for (var i = option; i < _options.Length; i++)
                SetRow(_options[i], false);

            // The foot says something only for a command's result, or, with live commands, who is still missing or how the limits grow.
            // With commands off (the demo roster, live commands on hold) it stays quiet, like the map's strip.
            if (_messageKey.Length > 0)
                _note.text = Lookup(_messageKey);
            else
                _note.text = commands && !demo ? Lookup(FootKey(roster.Employees)) : string.Empty;
            if (_messageKey.Length > 0 && _note.text.Length == 0)
                _note.text = Lookup(OpsContent.BuildError);
            _note.color = _messageIsError && _messageKey.Length > 0 ? MapHudPalette.Warn : MapHudPalette.InkSecondary;
            FitNote();

            // The employee the question is about is gone (the roster changed): nothing left to ask.
            if (_confirmOpen && !confirmFound)
                CloseFireConfirm();
            if (_confirmOpen)
            {
                _confirmTitle.text = Format(Lookup(OpsContent.StaffFireConfirmTitle), RoleName(_confirmRole), string.Empty);
                _confirmBody.text = Lookup(OpsContent.StaffFireConfirmBody);
                _confirmKeepLabel.text = Lookup(OpsContent.StaffFireConfirmKeep);
                _confirmFireLabel.text = fire;
                SetButton(_confirmFire, commands && !_pending);
            }

            Layout();
            return entry.Length > 0 && title.Length > 0 && headcount.Length > 0;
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

        /// <summary>
        /// The backend's verdict on one option. It can be hired: the Hire button. Refused for now (the role's
        /// limit, not enough money): the button off, with why under it. Locked: no button at all, a lock and the
        /// company level that opens it.
        /// </summary>
        void PresentVerdict(Row row, FacilityStaffOption choice, string hire, bool commands, CultureInfo culture)
        {
            var blocked = FacilityStaffRoles.BlockedKey(choice.BlockedReason);
            var level = choice.RequiredLevel.ToString("N0", culture);
            row.CanAct = choice.CanHire && blocked.Length == 0;
            row.ActionLabel.text = hire;
            if (row.CanAct)
            {
                row.Tag.text = Format(Lookup(OpsContent.StaffRequires), level, string.Empty);
                Show(row.TagIcon.gameObject, false);
                Show(row.Action.gameObject, true);
                SetAction(row, commands && !_pending, null);
                return;
            }

            var waits = choice.BlockedReason == FacilityStaffRoles.BlockedLimit || choice.BlockedReason == FacilityStaffRoles.BlockedFunds;
            if (waits)
            {
                row.Tag.text = Format(Lookup(OpsContent.StaffRequires), level, string.Empty);
                Show(row.TagIcon.gameObject, false);
                Show(row.Action.gameObject, true);
                SetAction(row, false, Lookup(blocked));
                return;
            }

            row.Tag.text = Format(Lookup(OpsContent.StaffUnlocks), level, string.Empty);
            Show(row.TagIcon.gameObject, row.TagIcon.sprite != null);
            Show(row.Action.gameObject, false);
            SetAction(row, false, null);
        }

        string Effect(FacilityStaffEffects effects, CultureInfo culture)
        {
            var text = string.Empty;
            if (effects.PrepLoadsPerHour > 0)
                text = Join(text, Format(Lookup(OpsContent.StaffEffectPrep), effects.PrepLoadsPerHour.ToString("N0", culture), string.Empty));
            if (effects.RampLoadsPerHour > 0)
                text = Join(text, Format(Lookup(OpsContent.StaffEffectRamp), effects.RampLoadsPerHour.ToString("N0", culture), string.Empty));
            if (effects.OfflineCapBonus)
                text = Join(text, Lookup(OpsContent.StaffEffectManager));
            return text;
        }

        /// <summary>The role's own icon on a card or a role header; the staff badge for a role the client does not know.</summary>
        static void SetRoleIcon(Row row, string role)
        {
            if (row.Icon == null || row.IconRole == role)
                return;

            row.IconRole = role;
            var sprite = UiIcons.Get(RoleIcon(role));
            if (sprite == null)
                sprite = UiIcons.Get(UiIcons.Staff);
            row.Icon.sprite = sprite;
            row.Icon.enabled = sprite != null;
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

        static string RoleName(string role)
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

            var pad = FacilityStaffLayout.PadPoints * u;
            Box(_panel, m.Panel.x / scale, m.Panel.y / scale, m.Panel.width / scale, m.Panel.height / scale);

            // Header: the title with the demo badge, the totals under it, the close button.
            FitButton(_close, m.Close, m.Panel);
            var headerTop = (m.Panel.yMax - m.Header.yMax) / scale + FacilityStaffLayout.HeaderTopPoints * u;
            var titleH = FacilityStaffLayout.HeaderTitlePoints * u;
            var closeX = (m.Close.xMin - m.Panel.x) / scale;
            var titleW = Mathf.Min(_title.preferredWidth + 1f, Mathf.Max(0f, closeX - pad));
            TopLeft(_title.rectTransform, pad, headerTop, titleW, titleH);
            var badgeH = UiMetrics.BadgeHeight * u;
            var badgeX = pad + titleW + UiMetrics.Edge * u;
            var badgeW = Mathf.Min(_demo.preferredWidth + BadgePadPoints * 2f * u, Mathf.Max(0f, closeX - badgeX));
            TopLeft(_demoPlate.rectTransform, badgeX, headerTop + (titleH - badgeH) * 0.5f, badgeW, badgeH);
            Local(_summary.rectTransform, m.Summary);
            FacilityBuildPanel.ClipLine(_summary);
            Local(_note.rectTransform, m.Note);
            FacilityBuildPanel.ClipLine(_note);
            Show(_noteRule.gameObject, _noteShown);
            if (_noteShown)
            {
                var ruleY = (m.Note.yMax - m.Panel.y) / scale + FacilityStaffLayout.GapPoints * u * 0.5f;
                Box(_noteRule.rectTransform, pad, ruleY, m.Note.width / scale, UiMetrics.LineWidth * u);
            }

            // Tabs: one dark track, the selected half lit.
            Show(_tabs.gameObject, _tabbed);
            if (_tabbed)
            {
                Local(_tabs, m.Tabs);
                var track = (RectTransform)_tabs.Find("Track");
                var trackH = TabTrackPoints * u;
                var tabsH = m.Tabs.height / scale;
                Box(track, 0f, (tabsH - trackH) * 0.5f, m.Tabs.width / scale, trackH);
                LayoutTab(_tabHired, _tabHiredPlate, _tabHiredLabel, m.TabHired, !_showHire);
                LayoutTab(_tabHire, _tabHirePlate, _tabHireLabel, m.TabHire, _showHire);
            }

            Local(_viewport, m.List);
            _viewHeight = m.List.height / scale;
            LayoutList();

            // The dismiss question, over the foot of the panel.
            Local(_confirm, m.Confirm);
            var confirmW = m.Confirm.width / scale;
            var buttonsTop = (m.ConfirmKeep.yMax - m.Confirm.y) / scale;
            var bodyH = UiType.Secondary.LineHeight(u);
            Box(_confirmBody.rectTransform, pad, buttonsTop + UiMetrics.GapCards * u, confirmW - pad * 2f, bodyH);
            var titleBottom = buttonsTop + UiMetrics.GapCards * u + bodyH + UiMetrics.GapIcon * u;
            Box(_confirmTitle.rectTransform, pad, titleBottom, confirmW - pad * 2f, Mathf.Max(0f, m.Confirm.height / scale - titleBottom - pad * 0.6f));
            FitButton(_confirmKeep, m.ConfirmKeep, m.Confirm);
            FitButton(_confirmFire, m.ConfirmFire, m.Confirm);
        }

        void LayoutTab(Button tab, Image plate, Text label, Rect screen, bool selected)
        {
            var m = _metrics;
            var u = _unit;
            var scale = m.CanvasScale;
            var rect = (RectTransform)tab.transform;
            Box(rect, (screen.x - m.Tabs.x) / scale, (screen.y - m.Tabs.y) / scale, screen.width / scale, screen.height / scale);
            var inset = TabInsetPoints * u;
            var height = (TabTrackPoints - TabInsetPoints * 2f) * u;
            var plateRect = plate.rectTransform;
            plateRect.anchorMin = new Vector2(0f, 0.5f);
            plateRect.anchorMax = new Vector2(1f, 0.5f);
            plateRect.pivot = new Vector2(0.5f, 0.5f);
            plateRect.sizeDelta = new Vector2(-inset * 2f, height);
            plateRect.anchoredPosition = Vector2.zero;
            if (plate.gameObject.activeSelf != selected)
                plate.gameObject.SetActive(selected);
            label.color = selected ? MapHudPalette.Ink : MapHudPalette.InkMuted;
        }

        /// <summary>
        /// Stacks the rows the list shows: one tab's rows, or (without tabs) the hired staff and then the hire
        /// options, each under its title.
        /// </summary>
        void LayoutList()
        {
            var u = _unit;
            var gap = FacilityStaffLayout.RowGapPoints * u;
            var sectionH = FacilityStaffLayout.SectionPoints * u;
            var rowH = FacilityStaffLayout.RowPoints * u;
            var optionH = FacilityStaffLayout.OptionRowPoints * u;
            var roleH = FacilityStaffLayout.RoleRowPoints * u;
            var showHired = !_tabbed || !_showHire || _noRoster;
            var showHire = !_tabbed || (_showHire && !_noRoster);
            Show(_hiredGroup.gameObject, showHired);
            Show(_hireGroup.gameObject, showHire);
            Show(_hiredTitle.gameObject, !_tabbed);
            Show(_hireTitle.gameObject, !_tabbed);

            // Your staff.
            var y = 0f;
            if (!_tabbed)
            {
                Top(_hiredTitle.rectTransform, 0f, y, sectionH);
                y += sectionH;
            }

            for (var i = 0; i < _employees.Length; i++)
            {
                if (!Visible(_employees[i]))
                    continue;

                LayoutEmployee(_employees[i], y, rowH);
                y += rowH + gap;
            }

            if (_empty.gameObject.activeSelf)
            {
                Top(_empty.rectTransform, CardPadPoints * u, y, rowH * 0.6f);
                y += rowH * 0.6f + gap;
            }

            if (_emptyAction.gameObject.activeSelf)
            {
                var action = (RectTransform)_emptyAction.transform;
                TopLeft(action, CardPadPoints * u, y + gap, FacilityStaffLayout.EntryWidthPoints * u, UiMetrics.SecondaryHeight * u);
                _emptyAction.GetComponent<UiButtonFace>().FitTouch();
                y += FacilityStaffLayout.TouchPoints * u + gap * 2f;
            }

            var hiredH = Mathf.Max(0f, y - gap);

            // Hire.
            y = 0f;
            if (!_tabbed)
            {
                Top(_hireTitle.rectTransform, 0f, y, sectionH);
                y += sectionH;
            }

            var option = 0;
            for (var r = 0; r < _roles.Length; r++)
            {
                if (!Visible(_roles[r]))
                    continue;

                var header = _roles[r];
                LayoutRole(header, y, roleH);
                y += roleH;
                while (option < _options.Length && Visible(_options[option]) && _options[option].Role == header.Role)
                {
                    LayoutOption(_options[option], y, optionH);
                    y += optionH + gap;
                    option++;
                }
            }

            var hireH = Mathf.Max(0f, y - gap);
            var total = 0f;
            if (showHired)
            {
                Top(_hiredGroup, 0f, total, hiredH);
                total += hiredH;
            }

            if (showHired && showHire)
                total += gap;
            if (showHire)
            {
                Top(_hireGroup, 0f, total, hireH);
                total += hireH;
            }

            _content.sizeDelta = new Vector2(0f, total);
            var scrolls = total > _viewHeight + 1f;
            _scroll.vertical = scrolls;
            if (!scrolls)
                _content.anchoredPosition = Vector2.zero;
            ApplyFade();
        }

        void LayoutEmployee(Row row, float y, float height)
        {
            var u = _unit;
            var pad = CardPadPoints * u;
            var top = CardTopPoints * u;
            Top(row.Rect, 0f, y, height);
            var icon = UiMetrics.IconNav * u;
            var titleH = UiType.CardTitleStrong.LineHeight(u);
            var lineH = UiType.Secondary.LineHeight(u);
            TopLeft(row.Icon.rectTransform, pad, top + (titleH - icon) * 0.5f, icon, icon);
            var buttonW = FacilityStaffLayout.ButtonWidthPoints * u;
            PlaceAction(row, buttonW, 0f);
            var left = pad + icon + UiMetrics.GapCards * u;
            var right = pad + buttonW + UiMetrics.GapCards * u;
            // On a narrow panel a long role name leaves no room for the level beside it: the level then opens
            // the line under the name instead of being cut.
            var room = _metrics.List.width / _metrics.CanvasScale - left - right;
            var beside = row.Title.preferredWidth + row.Tag.preferredWidth + 2f + UiMetrics.Edge * u <= room;
            Show(row.Tag.gameObject, beside);
            row.Line1.text = beside ? row.Pay : Join(row.Tag.text, row.Pay);
            LayoutTitle(row, left, right, top, titleH, false);
            Line(row.Line1.rectTransform, left, right, top + titleH, lineH);
            Line(row.Line2.rectTransform, left, right, top + titleH + lineH, lineH);
            FacilityBuildPanel.ClipLine(row.Line1);
            // A long effect line steps down on a narrow panel; its end is the part that matters.
            MapTextFit.Line(row.Line2, row.Line2.text, UiType.Secondary.FontSize(u), Mathf.RoundToInt(11f * u));
        }

        void LayoutRole(Row row, float y, float height)
        {
            var u = _unit;
            var pad = UiMetrics.GapIcon * u;
            Top(row.Rect, 0f, y, height);
            var icon = UiMetrics.IconRow * u;
            TopLeft(row.Icon.rectTransform, pad, (height - icon) * 0.5f, icon, icon);
            var left = pad + icon + UiMetrics.GapCards * u;
            Line(row.Title.rectTransform, left, pad, 0f, height);
            Line(row.Tag.rectTransform, left, pad, 0f, height);
        }

        void LayoutOption(Row row, float y, float height)
        {
            var u = _unit;
            var pad = CardPadPoints * u;
            var top = CardTopPoints * u;
            Top(row.Rect, 0f, y, height);
            var titleH = UiType.CardTitleStrong.LineHeight(u);
            var lineH = UiType.Secondary.LineHeight(u);
            var buttonW = FacilityStaffLayout.ButtonWidthPoints * u;
            var button = row.Action.gameObject.activeSelf;
            // With a reason under it, the button moves up so the pair stays in the card's middle.
            PlaceAction(row, buttonW, row.Reason.Length > 0 ? ReasonPoints * u * 0.5f : 0f);
            var right = button ? pad + buttonW + UiMetrics.GapCards * u : pad;
            LayoutTitle(row, pad, pad, top, titleH, row.TagIcon.gameObject.activeSelf);
            Line(row.Line1.rectTransform, pad, right, top + titleH, lineH);
            Line(row.Line2.rectTransform, pad, right, top + titleH + lineH, lineH);
            Line(row.Line3.rectTransform, pad, right, top + titleH + lineH * 2f, lineH);
            FacilityBuildPanel.ClipLine(row.Line1);
            FacilityBuildPanel.ClipLine(row.Line2);
            FacilityBuildPanel.ClipLine(row.Line3);
        }

        /// <summary>The title, then its quieter tag (the level, the condition) on the same line, after a lock when there is one.</summary>
        void LayoutTitle(Row row, float left, float right, float top, float height, bool lockShown)
        {
            var u = _unit;
            var titleW = row.Title.preferredWidth + 1f;
            TopLeft(row.Title.rectTransform, left, top, titleW, height);
            var x = left + titleW + UiMetrics.Edge * u;
            if (lockShown)
            {
                var icon = UiMetrics.IconInline * u;
                TopLeft(row.TagIcon.rectTransform, x, top + (height - icon) * 0.5f, icon, icon);
                x += icon + UiMetrics.GapIcon * u;
            }

            Line(row.Tag.rectTransform, x, right, top, height);
            FacilityBuildPanel.ClipLine(row.Tag);
        }

        /// <summary>The row's button at its right edge, in the row's middle (moved up by <paramref name="lift"/>).</summary>
        void PlaceAction(Row row, float width, float lift)
        {
            var u = _unit;
            var rect = (RectTransform)row.Action.transform;
            rect.anchorMin = new Vector2(1f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.sizeDelta = new Vector2(width, UiMetrics.SecondaryHeight * u);
            rect.anchoredPosition = new Vector2(-CardPadPoints * u, lift);
            row.Face.FitTouch();
        }

        /// <summary>
        /// The fades along the list's edges: at the bottom as long as what is still to scroll to, at the top as long
        /// as what has scrolled away, each at most <see cref="FacilityStaffLayout.ListFadePoints"/>; so a list at
        /// rest starts sharp and whole, and its last card ends whole. The soft mask keeps one softness while the
        /// list scrolls; an edge that should fade less is pushed out of the window, where the hard mask cuts.
        /// Written only when a whole number changes.
        /// </summary>
        /// <summary>Gives the note its band when it has a line, and the list the room back when it has none.</summary>
        void FitNote()
        {
            var shown = _note.text.Length > 0;
            Show(_note.gameObject, shown);
            if (shown == _noteShown)
                return;

            _noteShown = shown;
            if (_placed)
                _metrics = FacilityStaffLayout.Evaluate(_screenWidth, _screenHeight, _safeArea, _tabbed, _noteShown);
        }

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
            for (var i = 0; i < _options.Length; i++)
                _options[i] = null;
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

        /// <summary>Makes the panel (once): the glass, the header, the tabs, the list with every row, the dismiss question; all hidden.</summary>
        void EnsureScreen()
        {
            if (_screenBuilt || !_built)
                return;

            _screenBuilt = true;
            var root = (RectTransform)transform;
            var u = _unit;

            // The glass takes touches, so the facility does not pan under the panel; beside it the facility stays live.
            _panel = UiGlass.Panel(root, ScreenName, u, out var panelFill);
            panelFill.color = PanelGlass;
            // Opening fades the panel in (Effects quality Low: at once).
            UiPanelFade.Attach(_panel.gameObject);
            _title = Label(_panel, "Title", UiType.PanelTitle, u);
            UiGlass.Badge(_panel, "DemoPlate", u, out _demoPlate);
            _demo = Label(_demoPlate.transform, "Demo", UiType.Badge, u);
            _demo.alignment = TextAnchor.MiddleCenter;
            OverlayWidgets.Stretch(_demo.rectTransform);
            _summary = Label(_panel, "Summary", UiType.Label, u);
            _summary.color = MapHudPalette.InkSecondary;
            _close = UiButtons.Icon(_panel, "Close", UiIcons.Close, u);
            _close.onClick.AddListener(() => Close());
            _note = Label(_panel, "Note", UiType.Label, u);
            // A quiet rule between the list and the note: the list's fading last row never reads as part of the note.
            _noteRule = OverlayWidgets.Image(_panel, "NoteRule", MapHudPalette.LineQuiet, false, false);

            // Tabs.
            _tabs = OverlayWidgets.Node(_panel, "Tabs");
            var track = OverlayWidgets.Image(_tabs, "Track", MapHudPalette.Well, false, false);
            UiShapes.Round(track, UiShapes.Fill(), UiMetrics.RadiusCard * u);
            _tabHired = MakeTab(_tabs, "TabHired", u, out _tabHiredPlate, out _tabHiredLabel);
            _tabHired.onClick.AddListener(() => SelectTab(false));
            _tabHire = MakeTab(_tabs, "TabHire", u, out _tabHirePlate, out _tabHireLabel);
            _tabHire.onClick.AddListener(() => SelectTab(true));

            // The list: a hard mask with the window's own edges (its picture is never drawn) and a soft one for
            // the fade along the lower edge, as in the map's city panel.
            _viewport = OverlayWidgets.Node(_panel, "Viewport");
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

            _hiredGroup = OverlayWidgets.Node(_content, "Hired");
            _hireGroup = OverlayWidgets.Node(_content, "Hire");
            _hiredTitle = Label(_hiredGroup, "Title", UiType.Section, u);
            _hireTitle = Label(_hireGroup, "Title", UiType.Section, u);
            _empty = Label(_hiredGroup, "Empty", UiType.Secondary, u);
            _empty.gameObject.SetActive(false);
            _emptyAction = UiButtons.Secondary(_hiredGroup, "EmptyAction", u);
            _emptyActionLabel = _emptyAction.GetComponent<UiButtonFace>().Label;
            _emptyAction.onClick.AddListener(TapEmpty);
            _emptyAction.gameObject.SetActive(false);

            for (var i = 0; i < _employees.Length; i++)
            {
                var slot = i;
                _employees[i] = MakeCard(_hiredGroup, "Employee" + i, u, true);
                // Dismissal cannot be taken back: the button asks first.
                _employees[i].Action.onClick.AddListener(() => AskFire(slot));
            }

            for (var i = 0; i < _roles.Length; i++)
                _roles[i] = MakeRoleRow(_hireGroup, "Role" + i, u);

            for (var i = 0; i < _options.Length; i++)
            {
                var slot = i;
                _options[i] = MakeCard(_hireGroup, "Option" + i, u, false);
                _options[i].Action.onClick.AddListener(() => Hire(slot));
            }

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
            // Written and laid out by the next refresh.
            _dirty = true;
        }

        /// <summary>The one button of an empty list: hire the first employee, or read again after a failed read.</summary>
        void TapEmpty()
        {
            if (!_noRoster)
            {
                SelectTab(true);
                return;
            }

            _source?.Refresh();
            _dirty = true;
            Refresh();
        }

        void AskFire(int employeeIndex)
        {
            if (CanSend())
                OpenFireConfirm(employeeIndex);
        }

        static Button MakeTab(Transform parent, string name, float unit, out Image plate, out Text label)
        {
            // The whole half takes the touch (44 pt high); the lit plate is the visible part.
            var hit = OverlayWidgets.Image(parent, name, OverlayWidgets.Clear, false, true);
            var button = hit.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = hit;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            plate = OverlayWidgets.Image(hit.transform, "Plate", MapHudPalette.CyanFill, false, false);
            UiShapes.Round(plate, UiShapes.Fill(), (UiMetrics.RadiusCard - TabInsetPoints) * unit);
            UiGlass.Outline(plate.transform, MapHudPalette.CyanLine, UiMetrics.RadiusCard - TabInsetPoints, UiMetrics.LineWidth, unit);
            label = Label(hit.transform, "Label", UiType.Section, unit);
            label.alignment = TextAnchor.MiddleCenter;
            OverlayWidgets.Stretch(label.rectTransform);
            UiPressFeel.Add(button).Shrink(UiFeel.SoftPressScale);
            return button;
        }

        /// <summary>A card of the list: an employee (with the role icon and Dismiss) or a hire option (with Hire or a lock).</summary>
        static Row MakeCard(Transform parent, string name, float unit, bool employee)
        {
            var row = new Row();
            row.Rect = UiGlass.Card(parent, name, unit, out var fill);
            // The list scrolls under a finger that starts on a card.
            fill.raycastTarget = false;
            row.Icon = UiGlass.Icon(row.Rect, "Icon", UiIcons.Staff, UiMetrics.IconNav, MapHudPalette.InkSecondary, unit);
            row.Icon.enabled = row.Icon.sprite != null;
            row.Icon.gameObject.SetActive(employee);
            row.Title = Label(row.Rect, "Title", UiType.CardTitleStrong, unit);
            row.Tag = Label(row.Rect, "Tag", UiType.Label, unit);
            row.Tag.color = MapHudPalette.InkSecondary;
            row.TagIcon = UiGlass.Icon(row.Rect, "Lock", UiIcons.Lock, UiMetrics.IconInline, MapHudPalette.InkSecondary, unit);
            row.TagIcon.gameObject.SetActive(false);
            row.Line1 = Label(row.Rect, "Line1", UiType.Secondary, unit);
            row.Line2 = Label(row.Rect, "Line2", UiType.Secondary, unit);
            row.Line3 = Label(row.Rect, "Line3", UiType.Secondary, unit);
            row.Line3.gameObject.SetActive(!employee);
            // Dismissal is the kit's irreversible secondary button (warning pink text and line).
            row.Action = UiButtons.Secondary(row.Rect, "Action", unit, employee);
            row.Face = row.Action.GetComponent<UiButtonFace>();
            row.ActionLabel = row.Face.Label;
            row.Rect.gameObject.SetActive(false);
            return row;
        }

        /// <summary>A role's line above its options: icon and name, with how many are hired of the limit at the right.</summary>
        static Row MakeRoleRow(Transform parent, string name, float unit)
        {
            var row = new Row();
            row.Rect = OverlayWidgets.Node(parent, name);
            row.Icon = UiGlass.Icon(row.Rect, "Icon", UiIcons.Staff, UiMetrics.IconRow, MapHudPalette.InkSecondary, unit);
            row.Icon.enabled = row.Icon.sprite != null;
            row.Title = Label(row.Rect, "Title", UiType.Section, unit);
            row.Title.color = MapHudPalette.Ink;
            row.Tag = Label(row.Rect, "Tag", UiType.Label, unit);
            row.Tag.alignment = TextAnchor.MiddleRight;
            row.Rect.gameObject.SetActive(false);
            return row;
        }

        static Text Label(Transform parent, string name, UiTextStyle style, float unit)
        {
            var text = UiGlass.Label(parent, name, style, unit);
            text.resizeTextForBestFit = false;
            return text;
        }

        void SetAction(Row row, bool on, string reason)
        {
            reason = reason ?? string.Empty;
            var changed = row.Reason != reason;
            row.Reason = reason;
            if (on)
            {
                if (row.Face.State != UiButtonState.Normal)
                    row.Face.Enable();
            }
            else if (row.Face.State != UiButtonState.Disabled || changed)
            {
                row.Face.Disable(reason.Length > 0 ? reason : null);
            }
        }

        static void SetButton(Button button, bool on)
        {
            var face = button.GetComponent<UiButtonFace>();
            if (on && face.State != UiButtonState.Normal)
                face.Enable();
            else if (!on && face.State != UiButtonState.Disabled)
                face.Disable(null);
        }

        static bool Usable(Row row)
        {
            return row.Action != null && row.Action.gameObject.activeSelf && row.Action.interactable;
        }

        static void SetRow(Row row, bool shown)
        {
            if (row.Rect.gameObject.activeSelf != shown)
                row.Rect.gameObject.SetActive(shown);
            if (!shown)
            {
                row.Id = string.Empty;
                row.Role = string.Empty;
                row.CanAct = false;
            }
        }

        static void HideRows(Row[] rows)
        {
            for (var i = 0; i < rows.Length; i++)
                SetRow(rows[i], false);
        }

        static bool Visible(Row row)
        {
            return row != null && row.Rect.gameObject.activeSelf;
        }

        static int CountShown(Row[] rows)
        {
            var n = 0;
            for (var i = 0; i < rows.Length; i++)
            {
                if (Visible(rows[i]))
                    n++;
            }

            return n;
        }

        /// <summary>A row as one text: the title with its tag, then each line it shows.</summary>
        static string RowText(Row[] rows, int index)
        {
            if (index < 0 || index >= rows.Length || !Visible(rows[index]))
                return string.Empty;

            var row = rows[index];
            var text = Join(row.Title.text, row.Tag.text);
            text = row.Pay.Length > 0 ? text + "\n" + row.Pay : AddLine(text, row.Line1);
            text = AddLine(text, row.Line2);
            return AddLine(text, row.Line3);
        }

        static string AddLine(string text, Text line)
        {
            return line != null && line.gameObject.activeSelf && line.text.Length > 0 ? text + "\n" + line.text : text;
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

        /// <summary>A full-width child, <paramref name="y"/> below its parent's top.</summary>
        static void Top(RectTransform rect, float inset, float y, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(inset, -(y + height));
            rect.offsetMax = new Vector2(-inset, -y);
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

        /// <summary>One line of text between a left and a right inset, <paramref name="top"/> below its parent's top.</summary>
        static void Line(RectTransform rect, float left, float right, float top, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(left, -(top + height));
            rect.offsetMax = new Vector2(-right, -top);
        }
    }
}
