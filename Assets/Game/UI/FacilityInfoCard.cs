using System;
using System.Globalization;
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
    /// The facility's info card: a tap on a ramp shows what it does now and the load of the truck on it, with a button that
    /// hurries its forklift, a tap on the
    /// building shows the staff, the saved earnings, the next upgrades with the level they need and the next part of the
    /// facility's growth, and a tap on the place
    /// of a ramp still to be built shows its price, time, level, what it adds and what the warehouse bonus becomes. Everything on it is what the HUD's, the
    /// build panel's and the staff screen's sources already hold; it reads nothing itself, computes nothing and wears the
    /// Demo mark whenever one of its lines is demo data.
    /// <para>
    /// It hangs under the shipment row at the right, or under the ramp summary at the left when it would cover what was
    /// tapped or a button. It is written again only when something it says changes, and is made on the first tap.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityInfoCard : MonoBehaviour
    {
        public const string ObjectName = "FacilityInfoCard";
        public const int MaxRows = 5;

        public const float WidthPoints = 264f;
        const float HeaderPoints = FacilityHudLayout.CardHeaderPoints;
        const float RowPoints = FacilityHudLayout.CardRowPoints;
        const float PadPoints = FacilityHudLayout.CardPadPoints;
        const float GapPoints = 6f;
        const float IconGapPoints = 8f;
        const float BadgePadPoints = 6f;
        const float RowsTopPoints = 2f;
        const float ActionWidthPoints = 96f;
        const float ActionPadPoints = 10f;

        FacilityHudLayout.Metrics _metrics;
        float _unit;
        float _builtUnit;
        bool _placed;

        RectTransform _glass;
        Image _icon;
        Text _title;
        Image _pip;
        Text _status;
        UiLevelTag _statusTag;
        bool _levelLocked;
        RectTransform _demoPlate;
        Text _demo;
        Button _close;
        RectTransform _rule;
        readonly Text[] _labels = new Text[MaxRows];
        readonly Text[] _values = new Text[MaxRows];
        Text _note;
        Button _action;
        Image _actionIcon;
        Text _actionLabel;

        IFacilityHudSource _hud;
        IFacilityBuildSource _build;
        IFacilityStaffSource _staff;
        FacilityPick _pick;
        Vector2 _tap;
        bool _open;
        bool _dirty;
        bool _listening;
        int _stamp;
        int _rows;
        Rect _rect;

        /// <summary>The card's Build button: the shell opens the build tray.</summary>
        public event Action BuildAsked;

        public bool IsOpen => _open;
        public FacilityPick Shown => _open ? _pick : default;
        public Rect ScreenRect => _open ? _rect : default;
        public string TitleText => _open ? _title.text : string.Empty;
        public string StatusText => _open ? _status.text : string.Empty;
        public string NoteText => _open && _note.gameObject.activeSelf ? _note.text : string.Empty;
        public bool DemoShown => _open && _demoPlate.gameObject.activeSelf;
        public int RowCount => _open ? _rows : 0;
        public string RowLabel(int index) => index < RowCount ? _labels[index].text : string.Empty;
        public string RowValue(int index) => index < RowCount ? _values[index].text : string.Empty;
        internal Button CloseButton => _close;
        internal Button ActionButton => _open && _action.gameObject.activeSelf ? _action : null;

        /// <summary>How many times the card was written; tests check it is not every frame.</summary>
        internal int Writes { get; private set; }

        public static FacilityInfoCard Attach(RectTransform root)
        {
            if (root == null)
                return null;
            var found = root.GetComponentInChildren<FacilityInfoCard>(true);
            if (found != null)
                return found;
            var item = new GameObject(ObjectName, typeof(RectTransform)) { hideFlags = HideFlags.DontSave };
            item.transform.SetParent(root, false);
            OverlayWidgets.Stretch((RectTransform)item.transform);
            return item.AddComponent<FacilityInfoCard>();
        }

        void OnEnable()
        {
            if (_listening)
                return;
            LocalizationSettings.SelectedLocaleChanged += OnLocale;
            _listening = true;
        }

        void OnDisable()
        {
            if (!_listening)
                return;
            LocalizationSettings.SelectedLocaleChanged -= OnLocale;
            _listening = false;
        }

        void OnLocale(Locale locale)
        {
            _dirty = true;
        }

        public void Apply(FacilityHudLayout.Metrics metrics)
        {
            _metrics = metrics;
            _unit = Mathf.Max(0.01f, metrics.Canvas(1f));
            _placed = true;
            _dirty = true;
        }

        /// <summary>Opens the card on <paramref name="pick"/>, or moves it there. <paramref name="tap"/> is where the finger was: the card keeps clear of it.</summary>
        public void Show(FacilityPick pick, Vector2 tap)
        {
            if (!_placed || pick.Kind == FacilityPickKind.None)
                return;
            _pick = pick;
            _tap = tap;
            _open = true;
            _dirty = true;
        }

        public void Close()
        {
            _open = false;
            if (_glass != null && _glass.gameObject.activeSelf)
                _glass.gameObject.SetActive(false);
        }

        /// <summary>
        /// Every frame from the shell while the card is open: a few compares; written again only when what it says changes.
        /// <paramref name="avoid"/> are the buttons and chips the card must not cover.
        /// </summary>
        public void Sync(IFacilityHudSource hud, IFacilityBuildSource build, IFacilityStaffSource staff, Rect[] avoid, int avoidCount)
        {
            if (!_open || !_placed)
                return;

            _hud = hud;
            _build = build;
            _staff = staff;
            // A place that became a ramp (its construction was claimed) goes on as that ramp.
            var ramps = hud != null ? hud.RampCount : 0;
            if (_pick.Kind == FacilityPickKind.RampPlace && _pick.Slot <= ramps)
                _pick = new FacilityPick(FacilityPickKind.Ramp, _pick.Slot);
            else if (_pick.Kind == FacilityPickKind.Ramp && _pick.Slot > ramps)
                _pick = new FacilityPick(FacilityPickKind.RampPlace, _pick.Slot);

            var stamp = Stamp();
            if (stamp == _stamp && !_dirty)
                return;

            _stamp = stamp;
            BuildSurface();
            // While the tables load there is nothing to write; the next frame tries again.
            _dirty = !Present();
            _glass.gameObject.SetActive(!_dirty);
            if (_dirty)
                return;
            Writes++;
            Lay(avoid, avoidCount);
        }

        internal int Collect(Rect[] into, int count)
        {
            if (_open && _glass != null && _glass.gameObject.activeSelf && count < into.Length)
                into[count++] = _rect;
            return count;
        }

        // ----- What it says -----

        /// <summary>A number that changes when a line of the card would. Does not allocate.</summary>
        int Stamp()
        {
            var hash = new HashCode();
            hash.Add(_pick.GetHashCode());
            if (_pick.Kind == FacilityPickKind.Ramp)
            {
                if (_hud.TryGetRamp(_pick.Slot - 1, out var ramp))
                {
                    hash.Add(ramp.HasTruck);
                    hash.Add(ramp.Docking);
                    hash.Add(ramp.Waiting);
                    hash.Add(FacilityHudLayout.Percent(ramp.LoadProgress));
                    hash.Add(_hud.CanHurry(_pick.Slot - 1));
                }

                if (_hud.TryGetRampShipment(_pick.Slot - 1, out var shipment, out var demo))
                {
                    hash.Add(shipment.ContractId);
                    hash.Add(shipment.CargoKey);
                    hash.Add(demo);
                }

                return hash.ToHashCode();
            }

            if (_build != null)
            {
                hash.Add(_build.IsReady);
                hash.Add(_build.IsDemo);
                for (var i = 0; i < _build.OptionCount; i++)
                {
                    var option = _build.GetOption(i);
                    hash.Add(option.NextOrdinal);
                    hash.Add(option.PriceMinor);
                    hash.Add(option.Locked);
                    hash.Add(option.LimitReached);
                    hash.Add(option.DepotBonus);
                }

                if (_build.TryGetConstruction(out var construction))
                {
                    hash.Add(construction.StructureId);
                    hash.Add(construction.RemainingMs / 1000L);
                }
            }

            if (_pick.Kind == FacilityPickKind.Building)
            {
                hash.Add(_hud != null ? _hud.RampCount : 0);
                hash.Add(OfflineEarnings.Current);
                hash.Add(FacilityGrowth.Version);
                if (_staff != null)
                {
                    hash.Add(_staff.IsDemo);
                    hash.Add(_staff.TryGetRoster(out var roster) ? roster : null);
                }
            }

            return hash.ToHashCode();
        }

        bool Present()
        {
            _rows = 0;
            _note.text = string.Empty;
            _status.text = string.Empty;
            _levelLocked = false;
            _statusTag.Hide();
            _action.gameObject.SetActive(false);
            _pip.color = MapHudPalette.InkMuted;
            var demo = false;
            switch (_pick.Kind)
            {
                case FacilityPickKind.Ramp:
                    demo = PresentRamp();
                    break;
                case FacilityPickKind.RampPlace:
                    demo = PresentPlace();
                    break;
                default:
                    demo = PresentBuilding();
                    break;
            }

            _demo.text = demo ? Lookup(OpsContent.FacilityDemo) : string.Empty;
            _demoPlate.gameObject.SetActive(_demo.text.Length > 0);
            return _title.text.Length > 0;
        }

        bool PresentRamp()
        {
            var culture = LocaleService.CurrentCulture;
            _icon.sprite = UiIcons.Get(UiIcons.Truck);
            _title.text = FacilityHud.Format(Lookup(OpsContent.FacilityInfoRamp), _pick.Slot.ToString("N0", culture), string.Empty);
            if (!_hud.TryGetRamp(_pick.Slot - 1, out var ramp) || !ramp.HasTruck)
            {
                _status.text = Lookup(OpsContent.FacilityRampFree);
                _note.text = Lookup(OpsContent.FacilityInfoFreeNote);
                return false;
            }

            _pip.color = MapHudPalette.Cyan;
            if (ramp.Waiting)
            {
                // The player's own truck: what it is missing is a job.
                _status.text = Lookup(OpsContent.FacilityInfoWaiting);
                _note.text = Lookup(OpsContent.FacilityInfoWaitingNote);
                _action.gameObject.SetActive(true);
                _actionIcon.sprite = UiIcons.Get(UiIcons.Contracts);
                _actionLabel.text = Lookup(OpsContent.ShopFindJob);
                return false;
            }

            _status.text = ramp.Docking
                ? Lookup(OpsContent.FacilityInfoDocking)
                : MapDispatchCopy.Join(
                    Lookup(OpsContent.FacilityRampLoading),
                    LocalizedFormatting.Percent(FacilityHudLayout.Percent(ramp.LoadProgress) / 100.0, culture, 0));
            if (_hud.CanHurry(_pick.Slot - 1))
            {
                _action.gameObject.SetActive(true);
                _actionIcon.sprite = UiIcons.Get(UiIcons.RouteFastest);
                _actionLabel.text = Lookup(OpsContent.FacilityInfoHurry);
                _note.text = Lookup(OpsContent.FacilityInfoHurryNote);
            }

            if (!_hud.TryGetRampShipment(_pick.Slot - 1, out var shipment, out var demo))
                return false;

            Row(OpsContent.FacilityShipmentCargo, FacilityHud.CargoText(shipment));
            Row(OpsContent.FacilityShipmentDestination, FacilityHud.DestinationText(shipment));
            Row(OpsContent.FacilityShipmentAmount, FacilityHud.AmountText(shipment));
            return demo;
        }

        bool PresentPlace()
        {
            var culture = LocaleService.CurrentCulture;
            _icon.sprite = UiIcons.Get(UiIcons.EventRoadWorks);
            _title.text = FacilityHud.Format(Lookup(OpsContent.FacilityInfoPlace), _pick.Slot.ToString("N0", culture), string.Empty);
            if (_build == null || !_build.IsReady || !TryRampOption(out var option))
            {
                _status.text = Lookup(OpsContent.FacilityRampFree);
                _note.text = Lookup(OpsContent.BuildEmpty);
                return false;
            }

            var site = SiteSlot(_build, _hud != null ? _hud.RampCount : 0);
            if (_pick.Slot == site && _build.TryGetConstruction(out var construction))
            {
                _pip.color = MapHudPalette.Cyan;
                _status.text = construction.IsFinished
                    ? Lookup(OpsContent.BuildFinished)
                    : FacilityHud.Format(
                        Lookup(OpsContent.FacilityConstructionProgress),
                        LocalizedFormatting.Percent(FacilityHudLayout.Percent(_build.ConstructionProgress) / 100.0, culture, 0),
                        string.Empty);
                if (!construction.IsFinished)
                    _note.text = FacilityBuildPanel.Format(
                        Lookup(OpsContent.BuildRemaining),
                        LocalizedFormatting.Duration(TimeSpan.FromSeconds(Math.Ceiling(construction.RemainingMs / 1000.0)), culture));
                return _build.IsDemo;
            }

            _status.text = Lookup(OpsContent.FacilityRampFree);
            var next = site > 0 ? site : option.Slot;
            if (option.LimitReached || option.Slot != _pick.Slot)
            {
                _note.text = FacilityHud.Format(Lookup(OpsContent.FacilityInfoLater), next.ToString("N0", culture), string.Empty);
                return false;
            }

            // Price and time share a line, so the card has room for the bonus on the smallest phone.
            RowText(
                MapDispatchCopy.Join(Lookup(OpsContent.FacilityInfoPrice), Lookup(OpsContent.FacilityInfoTime)),
                MapDispatchCopy.Join(
                    MapDeliveryResult.MoneyText(option.PriceMinor, option.Currency, option.Scale, culture),
                    LocalizedFormatting.Duration(TimeSpan.FromMilliseconds(option.DurationMs), culture)));
            Row(OpsContent.FacilityInfoLevel, option.RequiredLevel.ToString("N0", culture));
            Row(OpsContent.FacilityInfoGain, Effects(option, culture));
            // The same two numbers as on the build card: the backend's, none when it sends none.
            var bonus = option.DepotBonus;
            if (FacilityBuildPanel.ShowsBonus(bonus))
            {
                BonusRow(OpsContent.BuildDepotBonus, bonus.StandardFrom, bonus.StandardTo, culture);
                BonusRow(OpsContent.BuildDepotBonusCold, bonus.ColdFrom, bonus.ColdTo, culture);
                _note.text = Lookup(OpsContent.FacilityInfoBonusNote);
            }

            _levelLocked = option.Locked;
            if (option.Locked)
                _status.text = FacilityBuildPanel.Format(Lookup(OpsContent.BuildLocked), option.RequiredLevel.ToString("N0", culture));
            _action.gameObject.SetActive(option.CanSelect);
            _actionIcon.sprite = UiIcons.Get(UiIcons.Add);
            _actionLabel.text = Lookup(OpsContent.BuildOpen);
            return _build.IsDemo;
        }

        bool PresentBuilding()
        {
            var culture = LocaleService.CurrentCulture;
            _icon.sprite = UiIcons.Get(UiIcons.Warehouse);
            _title.text = Lookup(OpsContent.FacilityInfoBuilding);
            var ramps = _hud != null ? _hud.RampCount : 0;
            _status.text = FacilityHud.Format(Lookup(OpsContent.FacilityRampsTitle), ramps.ToString("N0", culture), string.Empty);
            _pip.color = MapHudPalette.Cyan;
            // The next part of the facility's growth, only while the server's delivery count is known.
            if (FacilityGrowth.TryNext(out var stage))
            {
                _note.text = FacilityHud.Format(
                    Lookup(OpsContent.FacilityGrowthNext),
                    Lookup(FacilityGrowth.NameKey(stage)),
                    FacilityGrowth.Deliveries.ToString("N0", culture) + "/" + FacilityGrowth.Need(stage).ToString("N0", culture));
            }

            var demo = false;
            var roster = default(FacilityStaffRoster);
            if (_staff != null && _staff.TryGetRoster(out roster) && roster != null)
            {
                demo = _staff.IsDemo;
                Row(OpsContent.StaffOpen, roster.TotalHired.ToString("N0", culture) + " / " + roster.MaxStaffTotal.ToString("N0", culture));
                Row(OpsContent.OfflineSalaries, FacilityBuildPanel.Format(
                    Lookup(OpsContent.StaffSalary),
                    MapDeliveryResult.MoneyText(roster.SalaryPerHour, roster.Currency, roster.Scale, culture)));
            }
            else
            {
                Row(OpsContent.StaffOpen, LocalizedFormatting.Missing);
            }

            var saved = OfflineEarnings.Current;
            if (saved != null && saved.Ready)
            {
                demo |= OfflineEarnings.Demo;
                Row(OpsContent.OfflineOpen, MapDeliveryResult.MoneyText(saved.ClaimableMinor, saved.Currency, saved.Scale, culture));
            }

            if (_build == null || !_build.IsReady)
                return demo;
            demo |= _build.IsDemo && _build.OptionCount > 0;
            for (var i = 0; i < _build.OptionCount; i++)
            {
                var option = _build.GetOption(i);
                Row(FacilityBuildTypes.NameKey(option.StructureType), Upgrade(option, culture));
                if (option.Locked && !option.LimitReached && _rows > 0)
                    _values[_rows - 1].color = UiLevelTag.Style.Color;
            }

            return demo;
        }

        /// <summary>"Level 3 · 15,500 LGC", "Requires level 6" while locked, "Limit reached" once all are built.</summary>
        static string Upgrade(FacilityBuildOption option, CultureInfo culture)
        {
            if (option.LimitReached)
                return Lookup(OpsContent.BuildLimitReached);
            var level = option.RequiredLevel.ToString("N0", culture);
            if (option.Locked)
                return FacilityBuildPanel.Format(Lookup(OpsContent.BuildLocked), level);
            return MapDispatchCopy.Join(
                FacilityBuildPanel.Format(Lookup(OpsContent.StaffLevel), level),
                MapDeliveryResult.MoneyText(option.PriceMinor, option.Currency, option.Scale, culture));
        }

        static string Effects(FacilityBuildOption option, CultureInfo culture)
        {
            var text = string.Empty;
            for (var i = 0; i < option.Effects.Length; i++)
            {
                var effect = FacilityBuildPanel.EffectText(option.Effects[i], option, culture);
                text = text.Length == 0 ? effect : MapDispatchCopy.Join(text, effect);
            }

            return text;
        }

        bool TryRampOption(out FacilityBuildOption option)
        {
            for (var i = 0; i < _build.OptionCount; i++)
            {
                option = _build.GetOption(i);
                if (option.StructureType == FacilityBuildTypes.ExtraRamp)
                    return true;
            }

            option = default;
            return false;
        }

        /// <summary>
        /// The dock slot an extra ramp is being built on, 0 for none: slots fill in order and one thing is built at a time
        /// (FACILITY_CONTRACT §0.5), so it is the one after the ramps in use.
        /// </summary>
        internal static int SiteSlot(IFacilityBuildSource build, int ramps)
        {
            return build != null && build.TryGetConstruction(out var construction)
                && construction.StructureType == FacilityBuildTypes.ExtraRamp
                    ? ramps + 1
                    : 0;
        }

        /// <summary>"Warehouse bonus … 15% → 17%"; no row when the structure leaves this bonus alone.</summary>
        void BonusRow(string labelKey, int fromBps, int toBps, CultureInfo culture)
        {
            RowText(FacilityBuildPanel.Format(Lookup(labelKey), string.Empty).Trim(), FacilityBuildPanel.BonusChange(fromBps, toBps, culture));
        }

        void Row(string labelKey, string value)
        {
            RowText(Lookup(labelKey), value);
        }

        void RowText(string label, string value)
        {
            if (_rows >= MaxRows || string.IsNullOrEmpty(value))
                return;
            _labels[_rows].text = label;
            _values[_rows].text = value;
            _values[_rows].color = UiType.Body.Color;
            _rows++;
        }

        static string Lookup(string key)
        {
            return FacilityHud.Lookup(OpsContent.Table, key);
        }

        /// <summary>"Find a job" at a ramp where the player's truck waits (tests replace it).</summary>
        internal System.Action JobsAsked { get; set; } = () => AppNavigation.ShowTab(AppTab.Contracts);

        /// <summary>
        /// The card's button: finds a job for the truck that waits at the ramp, hurries the forklift of one being loaded, or
        /// opens the build tray for a ramp place.
        /// </summary>
        void Act()
        {
            if (_pick.Kind == FacilityPickKind.Ramp && _hud != null && _hud.TryGetRamp(_pick.Slot - 1, out var ramp) && ramp.Waiting)
                JobsAsked();
            else if (_pick.Kind == FacilityPickKind.Ramp)
                _hud?.Hurry(_pick.Slot - 1);
            else
                BuildAsked?.Invoke();
        }

        // ----- How it is drawn -----

        void BuildSurface()
        {
            if (_glass != null && Mathf.Abs(_unit - _builtUnit) < 0.0005f)
                return;
            if (_glass != null)
                DestroyImmediate(_glass.gameObject);

            var u = _unit;
            _builtUnit = u;
            _glass = UiGlass.Chip(transform, "Card", u, UiMetrics.RadiusChip, out var fill);
            // It lies over the yard's white marks and the lamps' light, which would run through the text on the usual glass.
            fill.color = FacilityStaffPanel.PanelGlass;
            _glass.anchorMin = _glass.anchorMax = _glass.pivot = Vector2.zero;
            _icon = UiGlass.Icon(_glass, "Icon", UiIcons.Truck, UiMetrics.IconRow, MapHudPalette.InkSecondary, u);
            _title = UiGlass.Label(_glass, "Title", UiType.CardTitleStrong, u);
            _pip = OverlayWidgets.Image(_glass, "Pip", MapHudPalette.InkMuted, false, false);
            UiShapes.Round(_pip, UiShapes.Fill(), UiMetrics.StatusDot * 0.5f * u);
            _status = UiGlass.Label(_glass, "Status", UiType.Secondary, u);
            _statusTag = UiLevelTag.For(_status);
            _demoPlate = UiGlass.Badge(_glass, "DemoPlate", u, out _);
            _demo = UiGlass.Label(_demoPlate, "Demo", UiType.Badge, u);
            _demo.alignment = TextAnchor.MiddleCenter;
            OverlayWidgets.Stretch(_demo.rectTransform);
            _close = UiButtons.Icon(_glass, "Close", UiIcons.Close, u);
            _close.onClick.AddListener(Close);
            _rule = (RectTransform)OverlayWidgets.Image(_glass, "Rule", MapHudPalette.LineQuiet, false, false).transform;
            for (var i = 0; i < MaxRows; i++)
            {
                _labels[i] = UiGlass.Label(_glass, "Label" + i, UiType.Label, u);
                _values[i] = UiGlass.Label(_glass, "Value" + i, UiType.Body, u);
                _values[i].alignment = TextAnchor.MiddleRight;
            }

            _note = UiGlass.Label(_glass, "Note", UiType.Secondary, u);
            _note.horizontalOverflow = HorizontalWrapMode.Wrap;
            _note.alignment = TextAnchor.UpperLeft;
            _action = UiButtons.Secondary(_glass, "Build", u);
            FacilityBuildPanel.AddIconLabel(_action, UiIcons.Add, u, out _actionIcon, out _actionLabel);
            _action.onClick.AddListener(Act);
        }

        void Lay(Rect[] avoid, int avoidCount)
        {
            var u = _unit;
            var width = Mathf.Min(WidthPoints * u, (_metrics.Frame.width - _metrics.Margin * 2f) / _metrics.CanvasScale);
            var pad = PadPoints * u;
            var header = HeaderPoints * u;
            var icon = UiMetrics.IconRow * u;
            var left = pad + icon + IconGapPoints * u;

            FacilityHud.Anchor(_icon.rectTransform, new Vector2(0f, 1f), Vector2.zero, new Vector2(icon, icon));
            _icon.rectTransform.pivot = new Vector2(0f, 0.5f);
            _icon.rectTransform.anchoredPosition = new Vector2(pad, -header * 0.5f);

            // The close button's touch area fills the corner; the demo mark stands before it on the title's line.
            var touch = UiMetrics.MinTouch * u;
            var close = (RectTransform)_close.transform;
            close.anchorMin = close.anchorMax = new Vector2(1f, 1f);
            close.pivot = new Vector2(0.5f, 0.5f);
            close.anchoredPosition = new Vector2(-touch * 0.5f, -touch * 0.5f);
            _close.GetComponent<UiButtonFace>().FitTouch();

            var titleH = UiType.CardTitleStrong.LineHeight(u);
            var statusH = UiType.Secondary.LineHeight(u);
            var top = Mathf.Max(0f, (header - titleH - statusH) * 0.5f);
            var right = touch;
            if (_demoPlate.gameObject.activeSelf)
            {
                var plate = _demo.preferredWidth + BadgePadPoints * 2f * u;
                _demoPlate.anchorMin = _demoPlate.anchorMax = new Vector2(1f, 1f);
                _demoPlate.pivot = new Vector2(1f, 0.5f);
                _demoPlate.sizeDelta = new Vector2(plate, UiMetrics.BadgeHeight * u);
                _demoPlate.anchoredPosition = new Vector2(-right, -(top + titleH * 0.5f));
                right += plate + GapPoints * u;
            }

            FacilityHud.Row(_title.rectTransform, left, right, top, titleH);
            var dot = UiMetrics.StatusDot * u;
            FacilityHud.Anchor(_pip.rectTransform, new Vector2(0f, 1f), Vector2.zero, new Vector2(dot, dot));
            _pip.rectTransform.pivot = new Vector2(0f, 0.5f);
            _pip.rectTransform.anchoredPosition = new Vector2(left, -(top + titleH + statusH * 0.5f));
            _pip.gameObject.SetActive(!_levelLocked);
            if (_levelLocked)
                _statusTag.Place(_status.text, left, top + titleH + u, statusH, width - left - touch, u);
            else
                FacilityHud.Row(_status.rectTransform, left + dot + GapPoints * u, touch, top + titleH, statusH);

            _rule.anchorMin = new Vector2(0f, 1f);
            _rule.anchorMax = new Vector2(1f, 1f);
            _rule.pivot = new Vector2(0.5f, 1f);
            _rule.sizeDelta = new Vector2(-pad * 2f, Mathf.Max(1f, UiMetrics.LineWidth * u));
            _rule.anchoredPosition = new Vector2(0f, -header);

            var y = header + RowsTopPoints * u;
            var row = RowPoints * u;
            for (var i = 0; i < MaxRows; i++)
            {
                var on = i < _rows;
                _labels[i].gameObject.SetActive(on);
                _values[i].gameObject.SetActive(on);
                if (!on)
                    continue;
                // The label keeps its own width; the value gets all the rest.
                var label = Mathf.Ceil(_labels[i].preferredWidth) + 1f;
                FacilityHud.Row(_labels[i].rectTransform, pad, width - pad - label, y, row);
                FacilityHud.Row(_values[i].rectTransform, pad + label + GapPoints * u, pad, y, row);
                y += row;
            }

            var note = _note.text.Length > 0;
            var action = _action.gameObject.activeSelf;
            _note.gameObject.SetActive(note);
            // Beside a note the button is as wide as its own words ("Auftrag finden" is longer than "İş bul").
            var glyph = _actionIcon.enabled ? (UiMetrics.IconRow + UiMetrics.GapIcon) * u : 0f;
            var buttonW = !action ? 0f : note
                ? Mathf.Max(ActionWidthPoints * u, glyph + Mathf.Ceil(_actionLabel.preferredWidth) + ActionPadPoints * 2f * u)
                : width - pad * 2f;
            if (note && action)
            {
                // Beside the button, on up to two lines: the card stays low enough for a notched phone.
                FacilityHud.Row(_note.rectTransform, pad, pad + buttonW + IconGapPoints * u, y, touch);
            }
            else if (note)
            {
                y += GapPoints * 0.5f * u;
                FacilityHud.Row(_note.rectTransform, pad, pad, y, row);
                _note.rectTransform.offsetMin = new Vector2(pad, -(y + row));
                // Not yet placed under a sized card: measured for the width it will have.
                var settings = _note.GetGenerationSettings(new Vector2(width - pad * 2f, 0f));
                var noteH = _note.cachedTextGeneratorForLayout.GetPreferredHeight(_note.text, settings) / _note.pixelsPerUnit;
                FacilityHud.Row(_note.rectTransform, pad, pad, y, noteH);
                y += noteH;
            }

            _note.alignment = action ? TextAnchor.MiddleLeft : TextAnchor.UpperLeft;
            if (action)
            {
                var button = (RectTransform)_action.transform;
                button.anchorMin = button.anchorMax = new Vector2(1f, 1f);
                button.pivot = new Vector2(0.5f, 0.5f);
                button.sizeDelta = new Vector2(buttonW, UiMetrics.SecondaryHeight * u);
                button.anchoredPosition = new Vector2(-pad - buttonW * 0.5f, -(y + touch * 0.5f));
                _action.GetComponent<UiButtonFace>().FitTouch();
                FacilityBuildPanel.CentreIconLabel(_actionIcon, _actionLabel, u);
                y += touch;
            }
            else
            {
                y += pad;
            }

            _rect = PlaceOn(_metrics, new Vector2(width, y) * _metrics.CanvasScale, _tap, avoid, avoidCount);
            _glass.sizeDelta = new Vector2(width, y);
            _glass.anchoredPosition = new Vector2(_rect.x, _rect.y) / _metrics.CanvasScale;
            FacilityBuildPanel.ClipLine(_title);
            FacilityBuildPanel.ClipLine(_status);
            for (var i = 0; i < _rows; i++)
                FacilityBuildPanel.ClipLine(_values[i]);
        }

        /// <summary>
        /// Where the card goes, in screen pixels: under the shipment row at the right edge, or under the ramp summary at the
        /// left when the right side covers what was tapped or something in <paramref name="avoid"/>. A side that covers a
        /// button is taken only when the other one covers one too.
        /// </summary>
        internal static Rect PlaceOn(FacilityHudLayout.Metrics metrics, Vector2 size, Vector2 tap, Rect[] avoid, int avoidCount)
        {
            var gap = GapPoints * metrics.Point;
            var right = new Rect(metrics.CardEmpty.xMax - size.x, metrics.CardEmpty.yMin - gap - size.y, size.x, size.y);
            var left = new Rect(metrics.Ramp.xMin, metrics.Ramp.yMin - gap - size.y, size.x, size.y);
            var tapped = UiMetrics.MinTouch * 0.5f * metrics.Point;
            return Cost(left, metrics.Frame, tap, tapped, avoid, avoidCount) < Cost(right, metrics.Frame, tap, tapped, avoid, avoidCount) ? left : right;
        }

        static int Cost(Rect rect, Rect frame, Vector2 tap, float tapped, Rect[] avoid, int avoidCount)
        {
            var cost = 0;
            if (rect.yMin < frame.yMin - 0.5f)
                cost += 4;
            for (var i = 0; i < avoidCount; i++)
            {
                if (rect.Overlaps(avoid[i]))
                {
                    cost += 2;
                    break;
                }
            }

            if (tap.x > rect.xMin - tapped && tap.x < rect.xMax + tapped && tap.y > rect.yMin - tapped && tap.y < rect.yMax + tapped)
                cost += 1;
            return cost;
        }
    }
}
