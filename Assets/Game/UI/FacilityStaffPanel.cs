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
    /// The facility staff screen (personel işe alım), in the facility shell's overlay canvas. A Staff
    /// button (bottom right, left of Build) opens it over the frame: the totals (hired / limit, salaries
    /// per hour), the hired staff with role, level, salary and effect (and Dismiss), and the hire
    /// options per role with the backend's limit (raised by extra ramps and the cold room), price,
    /// salary, effect and verdict (and Hire). It reads an <see cref="IFacilityStaffSource"/>; every
    /// number is the source's. Hire and Dismiss send one intent each and are never retried; without a
    /// session (the demo) they are drawn disabled with a note, as live commands stay on hold. Texts are
    /// rewritten only when the roster, the locale or the layout changes; the roster is read again every
    /// <see cref="RefreshSeconds"/> while open.
    /// In play only the Staff button is made with the Facility screen; the staff screen itself (header, both
    /// lists and their rows) is made the first time it opens, in the same frame. In Edit Mode it is made at once.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityStaffPanel : MonoBehaviour
    {
        public const string ObjectName = "FacilityStaffPanel";
        public const int MaxEmployees = 16;
        public const int MaxRoles = 3;
        public const int MaxLevels = 5;
        public const float RefreshSeconds = 2f;

        static readonly Color Surface = new Color(0.027f, 0.055f, 0.094f, 0.97f);
        static readonly Color RowFill = new Color(0.048f, 0.086f, 0.132f, 1f);
        static readonly Color Scrim = new Color(0f, 0f, 0f, 0.35f);

        sealed class Row
        {
            public RectTransform Rect;
            public Text Title;
            public Text Line1;
            public Text Line2;
            public Button Action;
            public Image ActionFace;
            public Text ActionLabel;
            public string Id = string.Empty;
            public string Role = string.Empty;
            public int Level;
            public bool CanAct;
        }

        sealed class Column
        {
            public RectTransform Rect;
            public Text Title;
            public ScrollRect Scroll;
            public RectTransform Content;
        }

        IFacilityStaffSource _source;
        Font _font;

        Button _entry;
        Text _entryLabel;
        Image _entryIcon;
        RectTransform _blocker;
        RectTransform _panel;
        Image _headerIcon;
        Text _title;
        Text _demo;
        Button _close;
        Text _summary;
        Text _note;
        Column _hired;
        Column _hire;
        Text _empty;
        readonly Row[] _employees = new Row[MaxEmployees];
        readonly Row[] _roles = new Row[MaxRoles];
        readonly Row[] _options = new Row[MaxRoles * MaxLevels];

        FacilityStaffLayout.Metrics _metrics;
        bool _built;
        bool _screenBuilt;
        bool _placed;
        bool _open;
        bool _entryHidden;
        bool _pending;
        bool _dirty = true;
        bool _listening;
        float _clock;
        string _messageKey = string.Empty;
        bool _messageIsError;
        FacilityStaffRoster _shown;

        public IFacilityStaffSource Source => _source;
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

        public int EmployeeRows => CountShown(_employees);
        public int RoleRows => CountShown(_roles);
        public int OptionRows => CountShown(_options);

        public string EmployeeText(int index) => RowText(_employees, index);
        public string RoleText(int index) => RowText(_roles, index);
        public string OptionText(int index) => RowText(_options, index);
        public string OptionActionText(int index) => index >= 0 && index < _options.Length && Visible(_options[index]) ? _options[index].ActionLabel.text : string.Empty;
        public bool OptionInteractable(int index) => index >= 0 && index < _options.Length && Visible(_options[index]) && _options[index].Action.interactable;
        public Button OptionButton(int index) => index >= 0 && index < _options.Length ? WithScreen()._options[index].Action : null;
        public bool EmployeeInteractable(int index) => index >= 0 && index < _employees.Length && Visible(_employees[index]) && _employees[index].Action.interactable;
        public Button EmployeeButton(int index) => index >= 0 && index < _employees.Length ? WithScreen()._employees[index].Action : null;

        /// <summary>Every text the screen draws, for the minimum-size and no-key checks (the staff screen is made for it).</summary>
        public Text[] Texts => WithScreen().GetComponentsInChildren<Text>(true);

        internal RectTransform PanelRect => WithScreen()._panel;
        internal RectTransform EntryRect => _entry != null ? (RectTransform)_entry.transform : null;
        internal RectTransform OptionRect(int index) => index >= 0 && index < _options.Length ? WithScreen()._options[index].Rect : null;
        internal RectTransform OptionActionRect(int index) => index >= 0 && index < _options.Length ? (RectTransform)WithScreen()._options[index].Action.transform : null;
        internal RectTransform EmployeeRect(int index) => index >= 0 && index < _employees.Length ? WithScreen()._employees[index].Rect : null;
        internal ScrollRect HireScroll => WithScreen()._hire != null ? _hire.Scroll : null;
        internal ScrollRect HiredScroll => WithScreen()._hired != null ? _hired.Scroll : null;

        /// <summary>True in play: the staff screen is made when first opened. False in Edit Mode: made with the panel.</summary>
        static bool MakesScreenOnDemand => Application.isPlaying;

        /// <summary>True once the staff screen (not only its button) exists.</summary>
        internal bool ScreenBuilt => _screenBuilt;

        /// <summary>This panel, with its staff screen made.</summary>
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
            panel.Build(font);
            return panel;
        }

        public void Bind(IFacilityStaffSource source)
        {
            _source = source;
            _pending = false;
            _messageKey = string.Empty;
            _shown = null;
            _dirty = true;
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
            _clock = 0f;
            _dirty = true;
            ApplyVisibility();
            Refresh();
            if (_hire != null)
                _hire.Content.anchoredPosition = Vector2.zero;
            if (_hired != null)
                _hired.Content.anchoredPosition = Vector2.zero;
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

        bool CanSend()
        {
            return _open && !_pending && _source != null && _source.CommandsAvailable;
        }

        void OnResult(FacilityStaffResult result)
        {
            _pending = false;
            if (result.Ok)
            {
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
            Build(ShellWidgets.Builtin());
            _metrics = FacilityStaffLayout.Evaluate(screenWidth, screenHeight, safeArea);
            _placed = true;
            Layout();
            _dirty = true;
            Refresh();
        }

        /// <summary>
        /// Writes the screen rects (pixels) of what the screen shows (the Staff button; the whole
        /// screen while open) after <paramref name="count"/> rects already in <paramref name="into"/>;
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
            if (!_dirty && ReferenceEquals(roster, _shown))
                return;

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

            var entry = _source != null && !_open && !_entryHidden;
            if (_entry.gameObject.activeSelf != entry)
                _entry.gameObject.SetActive(entry);
            if (!_screenBuilt)
                return;
            if (_panel.gameObject.activeSelf != _open)
                _panel.gameObject.SetActive(_open);
            if (_blocker.gameObject.activeSelf != _open)
                _blocker.gameObject.SetActive(_open);
        }

        /// <summary>Writes every line. False while the tables are not loaded yet (tried again next frame).</summary>
        bool Present(FacilityStaffRoster roster)
        {
            var culture = LocaleService.CurrentCulture;
            var entry = Lookup(OpsContent.StaffOpen);
            _entryLabel.text = entry;
            if (!_screenBuilt)
            {
                // Only the Staff button exists so far; opening writes the screen.
                Layout();
                return entry.Length > 0;
            }

            var title = Lookup(OpsContent.StaffTitle);
            _title.text = title;
            var demo = _source != null && _source.IsDemo;
            _demo.text = demo ? Lookup(OpsContent.FacilityDemo) : string.Empty;
            _demo.gameObject.SetActive(demo && _demo.text.Length > 0);
            var commands = _source != null && _source.CommandsAvailable;

            if (roster == null)
            {
                _summary.text = string.Empty;
                HideRows(_employees);
                HideRows(_roles);
                HideRows(_options);
                _empty.gameObject.SetActive(false);
                _note.text = Lookup(OpsContent.StaffHold);
                Layout();
                return entry.Length > 0;
            }

            var headcount = Format(Lookup(OpsContent.StaffHeadcount), roster.TotalHired.ToString("N0", culture), roster.MaxStaffTotal.ToString("N0", culture));
            var salaries = Format(Lookup(OpsContent.StaffSalaries), Money(roster.SalaryPerHour, roster, culture), string.Empty);
            _summary.text = Join(headcount, salaries);

            _hired.Title.text = Lookup(OpsContent.StaffHired);
            _hire.Title.text = Lookup(OpsContent.StaffHireTitle);

            var fire = Lookup(OpsContent.StaffFire);
            var shownEmployees = 0;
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
                row.Title.text = Join(RoleName(employee.Role), Format(Lookup(OpsContent.StaffLevel), employee.Level.ToString("N0", culture), string.Empty));
                row.Line1.text = Format(Lookup(OpsContent.StaffSalary), Money(employee.SalaryPerHour, roster, culture), string.Empty);
                row.Line2.text = Effect(employee.Effects, culture);
                row.ActionLabel.text = fire;
                row.CanAct = true;
                SetAction(row, commands && !_pending);
                shownEmployees++;
            }

            _empty.text = shownEmployees == 0 ? Lookup(OpsContent.StaffNone) : string.Empty;
            _empty.gameObject.SetActive(shownEmployees == 0);

            var hire = Lookup(OpsContent.StaffHire);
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
                header.Line1.text = Format(Lookup(OpsContent.StaffRoleCount), role.Hired.ToString("N0", culture), role.Limit.ToString("N0", culture));
                for (var o = 0; o < role.Options.Length && o < MaxLevels && option < _options.Length; o++)
                {
                    var choice = role.Options[o];
                    var row = _options[option++];
                    SetRow(row, true);
                    row.Role = role.Role;
                    row.Level = choice.Level;
                    row.Title.text = Join(
                        Format(Lookup(OpsContent.StaffLevel), choice.Level.ToString("N0", culture), string.Empty),
                        Format(Lookup(OpsContent.StaffRequires), choice.RequiredLevel.ToString("N0", culture), string.Empty));
                    row.Line1.text = Join(
                        Format(Lookup(OpsContent.StaffHirePrice), Money(choice.HirePrice, roster, culture), string.Empty),
                        Format(Lookup(OpsContent.StaffSalary), Money(choice.SalaryPerHour, roster, culture), string.Empty));
                    row.Line2.text = Effect(choice.Effects, culture);
                    // The backend's verdict: a blocked option names why instead of "Hire".
                    var blocked = FacilityStaffRoles.BlockedKey(choice.BlockedReason);
                    row.CanAct = choice.CanHire && blocked.Length == 0;
                    row.ActionLabel.text = row.CanAct ? hire : Lookup(blocked.Length > 0 ? blocked : OpsContent.StaffBlockedLocked);
                    SetAction(row, commands && !_pending && row.CanAct);
                }
            }

            for (var i = option; i < _options.Length; i++)
                SetRow(_options[i], false);

            if (_messageKey.Length > 0)
                _note.text = Lookup(_messageKey);
            else
                _note.text = commands ? Lookup(OpsContent.StaffLimitHint) : Lookup(OpsContent.StaffHold);
            if (_messageKey.Length > 0 && _note.text.Length == 0)
                _note.text = Lookup(OpsContent.BuildError);
            _note.color = _messageIsError && _messageKey.Length > 0 ? ShellPalette.Negative : ShellPalette.TextMuted;

            Layout();
            return entry.Length > 0 && title.Length > 0 && headcount.Length > 0;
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
            Place(_entry.transform as RectTransform, m.Entry);
            var buttonFont = m.CanvasFont(FacilityStaffLayout.ButtonPoints);
            var titleFont = m.CanvasFont(FacilityStaffLayout.TitlePoints);
            var bodyFont = m.CanvasFont(FacilityStaffLayout.BodyPoints);
            var captionFont = m.CanvasFont(FacilityStaffLayout.CaptionPoints);

            // Staff button: icon and label side by side.
            var entrySize = ((RectTransform)_entry.transform).sizeDelta;
            var icon = Mathf.Min(m.Canvas(22f), entrySize.y * 0.6f);
            var pad = m.Canvas(FacilityStaffLayout.PadPoints);
            AnchorLeft((RectTransform)_entryIcon.transform, pad, icon);
            Inset(_entryLabel.rectTransform, pad + icon + pad * 0.6f, pad * 0.5f);
            _entryLabel.fontSize = buttonFont;
            Clip(_entryLabel);
            if (!_screenBuilt)
                return;

            Place(_blocker, m.Frame);
            Place(_panel, m.Panel);

            // Header.
            var header = Local(m.Header, m.Panel);
            var headerIcon = m.Canvas(24f);
            PlaceLocal((RectTransform)_headerIcon.transform, new Rect(header.x + pad, header.y + (header.height - headerIcon) * 0.5f, headerIcon, headerIcon));
            var close = Local(m.Close, m.Panel);
            PlaceLocal((RectTransform)_close.transform, close);
            var closeIcon = ((RectTransform)_close.transform).Find("Icon") as RectTransform;
            if (closeIcon != null)
            {
                closeIcon.anchorMin = closeIcon.anchorMax = closeIcon.pivot = new Vector2(0.5f, 0.5f);
                closeIcon.sizeDelta = new Vector2(m.Canvas(24f), m.Canvas(24f));
                closeIcon.anchoredPosition = Vector2.zero;
            }

            var demoW = m.Canvas(64f);
            var titleX = header.x + pad + headerIcon + pad * 0.6f;
            PlaceLocal(_title.rectTransform, new Rect(titleX, header.y, Mathf.Max(1f, close.x - demoW - pad - titleX), header.height));
            PlaceLocal(_demo.rectTransform, new Rect(close.x - demoW - pad * 0.5f, header.y, demoW, header.height));
            _title.fontSize = titleFont;
            _demo.fontSize = captionFont;
            Clip(_title);

            PlaceLocal(_summary.rectTransform, Local(m.Summary, m.Panel));
            _summary.fontSize = bodyFont;
            Clip(_summary);
            PlaceLocal(_note.rectTransform, Local(m.Note, m.Panel));
            _note.fontSize = captionFont;
            Clip(_note);

            LayoutColumn(_hired, Local(m.Hired, m.Panel), titleFont);
            LayoutColumn(_hire, Local(m.Hire, m.Panel), titleFont);

            var rowH = m.Canvas(FacilityStaffLayout.RowPoints);
            var roleH = m.Canvas(FacilityStaffLayout.RoleRowPoints);
            var gap = m.Canvas(FacilityStaffLayout.RowGapPoints);
            var buttonW = m.Canvas(FacilityStaffLayout.ButtonWidthPoints);
            var touch = m.Touch / m.CanvasScale;

            var y = 0f;
            for (var i = 0; i < _employees.Length; i++)
            {
                if (!Visible(_employees[i]))
                    continue;
                LayoutRow(_employees[i], y, rowH, buttonW, touch, bodyFont, captionFont, pad);
                y += rowH + gap;
            }

            PlaceTop(_empty.rectTransform, pad, 0f, rowH);
            _empty.fontSize = bodyFont;
            SetContentHeight(_hired, Mathf.Max(y, _empty.gameObject.activeSelf ? rowH : 0f));

            y = 0f;
            var option = 0;
            for (var r = 0; r < _roles.Length; r++)
            {
                if (!Visible(_roles[r]))
                    continue;

                var header2 = _roles[r];
                PlaceTop(header2.Rect, 0f, y, roleH);
                PlaceTop(header2.Title.rectTransform, pad, 0f, roleH, 0.62f);
                PlaceTopRight(header2.Line1.rectTransform, pad, 0f, roleH, 0.38f);
                header2.Title.fontSize = bodyFont;
                header2.Line1.fontSize = captionFont;
                Clip(header2.Title);
                Clip(header2.Line1);
                y += roleH + gap;
                while (option < _options.Length && Visible(_options[option]) && _options[option].Role == header2.Role)
                {
                    LayoutRow(_options[option], y, rowH, buttonW, touch, bodyFont, captionFont, pad);
                    y += rowH + gap;
                    option++;
                }
            }

            SetContentHeight(_hire, y);
        }

        void LayoutRow(Row row, float y, float rowH, float buttonW, float touch, int bodyFont, int captionFont, float pad)
        {
            PlaceTop(row.Rect, 0f, y, rowH);
            var buttonH = Mathf.Max(touch, Mathf.Min(rowH - pad, touch * 1.1f));
            var button = (RectTransform)row.Action.transform;
            button.anchorMin = button.anchorMax = button.pivot = new Vector2(1f, 0.5f);
            button.sizeDelta = new Vector2(Mathf.Max(buttonW, touch), buttonH);
            button.anchoredPosition = new Vector2(-pad * 0.5f, 0f);
            Inset(row.ActionLabel.rectTransform, pad * 0.4f, 0f);
            row.ActionLabel.fontSize = captionFont;
            Clip(row.ActionLabel);

            var right = Mathf.Max(buttonW, touch) + pad;
            var lineH = (rowH - pad * 0.5f) / 3f;
            PlaceLine(row.Title.rectTransform, pad, right, pad * 0.25f, lineH);
            PlaceLine(row.Line1.rectTransform, pad, right, pad * 0.25f + lineH, lineH);
            PlaceLine(row.Line2.rectTransform, pad, right, pad * 0.25f + lineH * 2f, lineH);
            row.Title.fontSize = bodyFont;
            row.Line1.fontSize = captionFont;
            row.Line2.fontSize = captionFont;
            Clip(row.Title);
            Clip(row.Line1);
            Clip(row.Line2);
        }

        void LayoutColumn(Column column, Rect local, int titleFont)
        {
            PlaceLocal(column.Rect, local);
            var sectionH = _metrics.Canvas(FacilityStaffLayout.SectionPoints);
            PlaceTop(column.Title.rectTransform, 0f, 0f, sectionH);
            column.Title.fontSize = Mathf.Max(1, Mathf.RoundToInt(titleFont * 0.9f));
            var viewport = (RectTransform)column.Scroll.transform;
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = new Vector2(0f, -sectionH);
        }

        static void SetContentHeight(Column column, float height)
        {
            column.Content.sizeDelta = new Vector2(0f, height);
            var viewport = (RectTransform)column.Scroll.transform;
            var scrolls = height > viewport.rect.height + 1f;
            column.Scroll.vertical = scrolls;
            if (!scrolls)
                column.Content.anchoredPosition = Vector2.zero;
        }

        // ---- Build ----

        void Build(Font font)
        {
            if (_built)
                return;

            _built = true;
            _font = font != null ? font : ShellWidgets.Builtin();
            var root = (RectTransform)transform;

            _entry = MakeButton(root, "StaffEntry", ShellPalette.Action, out _entryLabel);
            _entryIcon = Icon(_entry.transform, "Icon", UiIcons.Staff, ShellPalette.Accent);
            _entry.onClick.AddListener(() => Open());
            _entry.gameObject.SetActive(false);
            if (!MakesScreenOnDemand)
                EnsureScreen();
        }

        /// <summary>Makes the staff screen (once): the frame blocker, the panel, both lists and every row, all hidden.</summary>
        void EnsureScreen()
        {
            if (_screenBuilt || !_built)
                return;

            _screenBuilt = true;
            var root = (RectTransform)transform;

            // Under the screen: the frame takes touches so the facility does not pan behind it.
            _blocker = Fill(root, "StaffBlocker", Scrim, true).rectTransform;
            _panel = Fill(root, "StaffScreen", Surface, true).rectTransform;
            // Opening fades the screen in (Effects quality Low: at once).
            UiPanelFade.Attach(_panel.gameObject);
            var outline = _panel.gameObject.AddComponent<Outline>();
            outline.effectColor = ShellPalette.Border;
            outline.effectDistance = new Vector2(1f, -1f);
            _headerIcon = Icon(_panel, "HeaderIcon", UiIcons.Team, ShellPalette.Accent);
            _title = Line(_panel, "Title", FontStyle.Bold, ShellPalette.Text);
            _demo = Line(_panel, "Demo", FontStyle.Bold, ShellPalette.AccentQuiet);
            _demo.alignment = TextAnchor.MiddleRight;
            _close = MakeButton(_panel, "Close", new Color(1f, 1f, 1f, 0f), out var closeLabel);
            closeLabel.gameObject.SetActive(false);
            Icon(_close.transform, "Icon", UiIcons.Close, ShellPalette.TextSecondary);
            _close.onClick.AddListener(() => Close());
            _summary = Line(_panel, "Summary", FontStyle.Normal, ShellPalette.TextSecondary);
            _note = Line(_panel, "Note", FontStyle.Normal, ShellPalette.TextMuted);

            _hired = MakeColumn(_panel, "Hired");
            _hire = MakeColumn(_panel, "Hire");
            _empty = Line(_hired.Content, "Empty", FontStyle.Normal, ShellPalette.TextMuted);
            _empty.gameObject.SetActive(false);

            for (var i = 0; i < _employees.Length; i++)
            {
                var slot = i;
                _employees[i] = MakeRow(_hired.Content, "Employee" + i, true);
                _employees[i].Action.onClick.AddListener(() => Fire(slot));
            }

            for (var i = 0; i < _roles.Length; i++)
                _roles[i] = MakeRow(_hire.Content, "Role" + i, false);

            for (var i = 0; i < _options.Length; i++)
            {
                var slot = i;
                _options[i] = MakeRow(_hire.Content, "Option" + i, true);
                _options[i].Action.onClick.AddListener(() => Hire(slot));
            }

            _panel.gameObject.SetActive(false);
            _blocker.gameObject.SetActive(false);
            // Written and laid out by the next refresh.
            _dirty = true;
        }

        Column MakeColumn(Transform parent, string name)
        {
            var column = new Column();
            column.Rect = Host(parent, name);
            column.Title = Line(column.Rect, "Title", FontStyle.Bold, ShellPalette.TextSecondary);
            var viewport = Fill(column.Rect, "Viewport", new Color(1f, 1f, 1f, 0f), true).rectTransform;
            viewport.gameObject.AddComponent<RectMask2D>();
            column.Content = Host(viewport, "Content");
            column.Content.anchorMin = new Vector2(0f, 1f);
            column.Content.anchorMax = new Vector2(1f, 1f);
            column.Content.pivot = new Vector2(0.5f, 1f);
            column.Content.anchoredPosition = Vector2.zero;
            column.Scroll = viewport.gameObject.AddComponent<ScrollRect>();
            column.Scroll.viewport = viewport;
            column.Scroll.content = column.Content;
            column.Scroll.horizontal = false;
            column.Scroll.vertical = false;
            column.Scroll.movementType = ScrollRect.MovementType.Clamped;
            column.Scroll.scrollSensitivity = 24f;
            return column;
        }

        Row MakeRow(Transform parent, string name, bool action)
        {
            var row = new Row();
            row.Rect = Fill(parent, name, action ? RowFill : new Color(0f, 0f, 0f, 0f), false).rectTransform;
            row.Title = Line(row.Rect, "Title", FontStyle.Bold, ShellPalette.Text);
            row.Line1 = Line(row.Rect, "Line1", FontStyle.Normal, ShellPalette.TextSecondary);
            row.Line2 = Line(row.Rect, "Line2", FontStyle.Normal, ShellPalette.TextMuted);
            if (!action)
                row.Line1.alignment = TextAnchor.MiddleRight;
            row.Action = MakeButton(row.Rect, "Action", ShellPalette.Action, out row.ActionLabel);
            row.ActionFace = row.Action.GetComponent<Image>();
            row.Action.gameObject.SetActive(action);
            row.Line2.gameObject.SetActive(action);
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
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.7f);
            button.colors = colors;
            label = Line(image.transform, "Label", FontStyle.Bold, ShellPalette.Text);
            label.alignment = TextAnchor.MiddleCenter;
            return button;
        }

        static void SetAction(Row row, bool interactable)
        {
            row.Action.interactable = interactable;
            row.ActionLabel.color = interactable ? ShellPalette.Text : ShellPalette.TextMuted;
            row.ActionFace.color = interactable ? ShellPalette.Accent * new Color(0.55f, 0.55f, 0.55f, 1f) : ShellPalette.Disabled;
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

        static string RowText(Row[] rows, int index)
        {
            if (index < 0 || index >= rows.Length || !Visible(rows[index]))
                return string.Empty;

            var row = rows[index];
            var text = row.Title.text;
            if (row.Line1.gameObject.activeSelf && row.Line1.text.Length > 0)
                text += "\n" + row.Line1.text;
            if (row.Line2.gameObject.activeSelf && row.Line2.text.Length > 0)
                text += "\n" + row.Line2.text;
            return text;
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
            text.font = _font;
            text.fontStyle = style;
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

        static RectTransform Host(Transform parent, string name)
        {
            var item = new GameObject(name, typeof(RectTransform));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            return (RectTransform)item.transform;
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
        Rect Local(Rect screen, Rect panel)
        {
            var scale = _metrics.CanvasScale;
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

        static void AnchorLeft(RectTransform rect, float left, float size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = new Vector2(left, 0f);
        }

        static void Inset(RectTransform rect, float left, float right)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, 0f);
            rect.offsetMax = new Vector2(-right, 0f);
        }

        /// <summary>A full-width child placed from the top of its parent.</summary>
        static void PlaceTop(RectTransform rect, float pad, float y, float height, float share = 1f)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(share, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.offsetMin = new Vector2(pad, -(y + height));
            rect.offsetMax = new Vector2(0f, -y);
        }

        static void PlaceTopRight(RectTransform rect, float pad, float y, float height, float share)
        {
            rect.anchorMin = new Vector2(1f - share, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.offsetMin = new Vector2(0f, -(y + height));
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
