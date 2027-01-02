using System;
using System.Globalization;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// The "Next goal" card (owner, 23 Dec): one small glass card under the top bar, at the left, with the one thing to
    /// do next (<see cref="MapGoals"/>), what the server says it takes and a thin line. A tap opens the screen it is
    /// done on; nothing is sent and nothing is given. A goal that was reached says so for a moment, then the next one
    /// comes. It steps aside for every panel, card, strip, menu and first-run screen, and city names never read under
    /// it. It looks at the reads twice a second and writes its texts only when something shown changed.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapGoalCard : MonoBehaviour
    {
        public const string ObjectName = "MapGoalCard";
        public const float DoneSeconds = 2.6f;

        const float LookSeconds = 0.5f;
        const float Height = 44f;
        const float MinWidth = 168f;
        const float MaxWidth = 236f;
        const float Pad = 10f;
        const float Gap = 8f;
        const float LineHeight = 3f;

        MapCommandShell _shell;
        RectTransform _card;
        MapPanelCover _cover;
        Image _icon;
        Image _chevron;
        Text _title;
        Text _detail;
        Image _track;
        Image _fill;
        Button _button;

        MapGoal _goal;
        MapGoal _reached;
        string _company = "";
        bool _demo;
        float _doneLeft;
        float _look;
        bool _dirty = true;
        bool _placedOnce;
        float _unit;
        float _width;
        float _height;
        float _lift;
        Rect _safe;

        /// <summary>Tests replace what hides the card; null asks the screen.</summary>
        internal Func<bool> BlockedForTests;

        internal bool Showing => _card != null && _card.gameObject.activeSelf;
        internal bool Confirming => _doneLeft > 0f;
        internal MapGoal Goal => _goal;
        internal string TitleText => _title != null ? _title.text : "";
        internal string DetailText => _detail != null ? _detail.text : "";
        internal Text[] Texts => new[] { _title, _detail };
        internal float LineShare => _track != null && _track.gameObject.activeSelf ? _fill.rectTransform.anchorMax.x : -1f;
        internal Button Button => _button;
        internal RectTransform CardRect => _card;

        public static MapGoalCard Attach(MapCommandShell shell)
        {
            var found = shell.transform.Find(ObjectName);
            if (found != null)
                return found.GetComponent<MapGoalCard>();
            var item = new GameObject(ObjectName, typeof(RectTransform)) { hideFlags = HideFlags.DontSave };
            item.transform.SetParent(shell.transform, false);
            var card = item.AddComponent<MapGoalCard>();
            card._shell = shell;
            return card;
        }

        void OnEnable()
        {
            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
            _look = 0f;
            _dirty = true;
        }

        void OnDisable()
        {
            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        }

        void OnLocaleChanged(UnityEngine.Localization.Locale locale)
        {
            _dirty = true;
        }

        /// <summary>The screen's size and safe area, as <see cref="MapRoadDecisionStrip.Place"/> takes them.</summary>
        public void Place(float width, float height, Rect safe, float lift = 0f)
        {
            _lift = lift;
            _width = width;
            _height = height;
            _safe = safe.width < 1f || safe.height < 1f ? new Rect(0f, 0f, width, height) : safe;
            var unit = UiScale.Unit(height, MapHudLayout.CanvasScale(width, height));
            if (_card != null && Mathf.Abs(unit - _unit) > 0.0001f)
                Build(unit);
            _unit = unit;
            _placedOnce = true;
            _dirty = true;
        }

        void Update()
        {
            if (!Application.isPlaying || !_placedOnce)
                return;
            Tick(Time.unscaledDeltaTime);
        }

        /// <summary>One frame (tests call it).</summary>
        internal void Tick(float seconds)
        {
            _look -= seconds;
            if (_look <= 0f)
            {
                _look = LookSeconds;
                Look();
            }

            var show = !_goal.IsNone || _doneLeft > 0f;
            show = show && !(BlockedForTests != null ? BlockedForTests() : Blocked());
            // The confirmation waits for a clear map: it is there to be seen.
            if (show && _doneLeft > 0f)
            {
                _doneLeft -= seconds;
                if (_doneLeft <= 0f)
                {
                    _dirty = true;
                    show = !_goal.IsNone;
                }
            }

            if (show && _dirty)
                Paint();
            if (_card != null && _card.gameObject.activeSelf != show)
                _card.gameObject.SetActive(show);
        }

        void Look()
        {
            var demo = MapDispatchDemo.Active || MapTopHud.DemoCompany();
            var facts = MapGoals.Read(demo);
            var next = MapGoals.Next(facts);
            var company = facts.CompanyId ?? "";
            if (company != _company || demo != _demo)
            {
                // Another company: nothing of the last one counts as reached.
                _company = company;
                _demo = demo;
                _goal = default;
                _doneLeft = 0f;
                _dirty = true;
            }

            // A read on its way leaves the list without an answer: the goal stays until there is one. A daily reward was
            // collected on its own screen, which has celebrated it: it just goes.
            if (next.IsNone && !_goal.IsNone && _goal.Kind != MapGoalKind.Daily && !MapGoals.Done(_goal, facts))
                return;
            if (next.Equals(_goal))
                return;
            if (!_goal.IsNone && !next.SameTarget(_goal) && MapGoals.Done(_goal, facts))
            {
                _reached = _goal;
                _doneLeft = DoneSeconds;
                AppAnalytics.Events.GoalDone(_goal.Kind.ToString(), _goal.Ordinal);
            }

            _goal = next;
            _dirty = true;
        }

        bool Blocked()
        {
            return MapGestures.FirstRunHoldsTaps
                || AppTutorial.AnyOpen
                || MapHeadquartersPanel.AnyOpen
                || AccountSignInPanel.AnyOpen
                || CompanyNamePanel.AnyOpen
                || NotificationPromptDialog.AnyOpen
                || (_shell != null && (_shell.ManagementOpen || _shell.SoonOpen || _shell.RegionMenuOpen || _shell.RegionLockedNoticeShowing
                    || _shell.State != MapCommandShell.PanelState.Closed))
                || MapPanelCover.AnyOpen(gameObject.scene, _cover);
        }

        /// <summary>Opens the screen the goal is done on. Sends nothing.</summary>
        internal void Open()
        {
            if (_goal.IsNone || _doneLeft > 0f || _shell == null)
                return;
            // A level is reached with deliveries.
            if (_goal.Level > 0 || _goal.Kind == MapGoalKind.FirstDelivery)
            {
                _shell.OpenJobs(MapJobCategory.Available);
                return;
            }

            switch (_goal.Kind)
            {
                case MapGoalKind.Truck:
                    _shell.OpenManagement(MapModule.Fleet);
                    if (_shell.Management != null && _shell.Management.Fleet != null)
                        _shell.Management.Fleet.OpenShop();
                    break;
                case MapGoalKind.City:
                    _shell.ShowCity(_goal.CityId);
                    break;
                case MapGoalKind.Daily:
                    CompanyShell.OpenDailyOnArrival = true;
                    AppNavigation.ShowTab(AppTab.Company);
                    break;
                case MapGoalKind.FirstStaff:
                    FacilityShell.OpenOnArrival = FacilityArrivalPanel.Staff;
                    AppNavigation.ShowTab(AppTab.Facility);
                    break;
                default:
                    FacilityShell.OpenOnArrival = FacilityArrivalPanel.Build;
                    AppNavigation.ShowTab(AppTab.Facility);
                    break;
            }
        }

        void Paint()
        {
            _dirty = false;
            if (_card == null)
                Build(_unit);
            var culture = LocaleService.CurrentCulture;
            var done = _doneLeft > 0f;
            var goal = done ? _reached : _goal;
            _title.text = Title(goal, culture);
            _detail.text = done ? Line(OpsContent.GoalDone) : Detail(goal, culture);
            _icon.sprite = UiIcons.Get(done ? UiIcons.Picked : Icon(goal));
            _detail.color = done ? MapHudPalette.Cyan : goal.Kind == MapGoalKind.Daily ? MapHudPalette.Amber : MapHudPalette.InkSecondary;
            _chevron.gameObject.SetActive(!done);
            var share = done ? 1f : goal.Progress;
            _track.gameObject.SetActive(share >= 0f);
            _fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(share), 1f);
            _fill.gameObject.SetActive(share > 0f);
            Layout(share >= 0f);
            // The tables may still be loading: written again with the next frame.
            if (_title.text.Length == 0)
                _dirty = true;
        }

        internal static string Title(MapGoal goal, CultureInfo culture)
        {
            if (goal.Kind == MapGoalKind.NextLevel)
                return With(OpsContent.GoalNextLevel, goal.Level.ToString(culture));
            if (goal.Gift)
                return With(OpsContent.GoalGift, goal.Level.ToString(culture));
            if (goal.Level > 0)
                return With(OpsContent.GoalLevel, LevelTo(goal.Level, culture));
            switch (goal.Kind)
            {
                case MapGoalKind.FirstDelivery:
                    return Line(OpsContent.GoalFirstDelivery);
                case MapGoalKind.Daily:
                    return Line(goal.Ordinal == 0 ? OpsContent.GoalDaily : OpsContent.GoalQuest);
                case MapGoalKind.FirstStaff:
                    return Line(OpsContent.GoalFirstStaff);
                case MapGoalKind.Truck:
                    return With(OpsContent.GoalTruck, goal.Ordinal.ToString(culture));
                case MapGoalKind.Ramp:
                    return goal.Ordinal <= MapGoals.StartRamps + 1
                        ? Line(OpsContent.GoalFirstRamp)
                        : With(OpsContent.GoalRamp, goal.Ordinal.ToString(culture));
                case MapGoalKind.City:
                    return With(OpsContent.GoalCity, MapCities.TryGet(goal.CityId, out var city) ? MapCities.Name(city, LocaleService.CurrentCode) : "");
                case MapGoalKind.ColdRoom:
                    return Line(OpsContent.GoalColdRoom);
                default:
                    return "";
            }
        }

        internal static string Detail(MapGoal goal, CultureInfo culture)
        {
            if (goal.Building)
                return Line(OpsContent.GoalBuilding);
            if (goal.Kind == MapGoalKind.Daily)
                return Line(OpsContent.ClaimCollect);
            if (goal.HasXp)
                return OverlayWidgets.Format(Line(OpsContent.GoalXp), goal.Xp.ToString("N0", culture), goal.NextXp.ToString("N0", culture));
            // Enough is enough: a balance past the price reads "15.500 / 15.500"; the whole of it stands in the top bar.
            if (goal.HasMoney && MapDeliveryResult.TryAmount(goal.Progress >= 1f ? goal.NeedMinor : goal.HaveMinor, goal.Scale, out var have))
                return LocalizedFormatting.WholeAmount(have, culture) + " / " + MapDeliveryResult.MoneyText(goal.NeedMinor, goal.Currency, goal.Scale, culture);
            return Line(OpsContent.GoalLabel);
        }

        /// <summary>Turkish says "3'e", "6'ya", "9'a"; the other languages use the plain number.</summary>
        internal static string LevelTo(int level, CultureInfo culture)
        {
            var text = level.ToString(culture);
            if (culture.TwoLetterISOLanguageName != "tr")
                return text;
            if (level % 10 == 0)
            {
                var tens = level / 10 % 10;
                return text + (tens == 2 || tens == 5 ? "'ye" : tens == 7 || tens == 8 ? "'e" : "'a");
            }

            switch (level % 10)
            {
                case 2:
                case 7:
                    return text + "'ye";
                case 6:
                    return text + "'ya";
                case 9:
                    return text + "'a";
                default:
                    return text + "'e";
            }
        }

        internal static string Icon(MapGoal goal)
        {
            if (goal.Gift)
                return UiIcons.Truck;
            if (goal.Level > 0)
                return UiIcons.Score;
            switch (goal.Kind)
            {
                case MapGoalKind.FirstDelivery:
                    return UiIcons.Destination;
                case MapGoalKind.Daily:
                    return UiIcons.Daily;
                case MapGoalKind.FirstStaff:
                    return UiIcons.Hire;
                case MapGoalKind.Truck:
                    return UiIcons.Truck;
                case MapGoalKind.City:
                    return UiIcons.City;
                case MapGoalKind.ColdRoom:
                    return UiIcons.ColdChain;
                default:
                    return UiIcons.Warehouse;
            }
        }

        static string Line(string key)
        {
            return FacilityHud.Lookup(OpsContent.Table, key);
        }

        static string With(string key, string value)
        {
            return OverlayWidgets.Format(Line(key), value);
        }

        void Layout(bool line)
        {
            var point = UiScale.Screen(_height);
            var screenSafe = Rect.MinMaxRect(_safe.xMin, _safe.yMin - _lift, _safe.xMax, _safe.yMax);
            MapPlayArea.Chrome(_width, _height, screenSafe, point, out var top, out _);
            const float textX = Pad + UiMetrics.IconNav + Gap;
            var right = Pad * 0.5f + UiMetrics.IconRow + 2f;
            _title.fontSize = UiType.Section.FontSize(_unit);
            _detail.fontSize = UiType.Label.FontSize(_unit);
            var words = Mathf.Max(_title.preferredWidth, _detail.preferredWidth) / _unit + 2f;
            var width = Mathf.Min(Mathf.Clamp(textX + words + right, MinWidth, MaxWidth), _safe.width / point - UiMetrics.Edge * 2f);
            var rect = new Rect(_safe.xMin + UiMetrics.Edge * point, top.yMin - (4f + Height) * point, width * point, Height * point);
            MapManagementLayout.Place(_card, rect, _safe, point / _unit);

            var text = width - textX - right;
            var y = line ? 4f : 6f;
            Set((RectTransform)_icon.transform, Pad, (Height - UiMetrics.IconNav) * 0.5f, UiMetrics.IconNav, UiMetrics.IconNav);
            Set(_title.rectTransform, textX, y, text, 17f);
            Set(_detail.rectTransform, textX, y + 16f, text, 15f);
            Set(_track.rectTransform, textX, Height - 5f - LineHeight, text, LineHeight);
            Set((RectTransform)_chevron.transform, width - Pad * 0.5f - UiMetrics.IconRow, (Height - UiMetrics.IconRow) * 0.5f, UiMetrics.IconRow, UiMetrics.IconRow);
            MapTextFit.Line(_title, _title.text, UiType.Section.FontSize(_unit), Mathf.RoundToInt(12f * _unit));
        }

        void Set(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x * _unit, -y * _unit);
            rect.sizeDelta = new Vector2(width * _unit, height * _unit);
        }

        void Build(float unit)
        {
            _unit = unit;
            if (_card != null)
            {
                if (Application.isPlaying)
                    Destroy(_card.gameObject);
                else
                    DestroyImmediate(_card.gameObject);
            }

            OverlayWidgets.Stretch((RectTransform)transform);
            _card = UiGlass.Chip(transform, "GoalCard", unit, UiMetrics.RadiusCard, out var fill);
            // Denser than the bar's glass: the coast and the roads never disturb the small text.
            fill.color = new Color(MapHudPalette.Glass.r, MapHudPalette.Glass.g, MapHudPalette.Glass.b, 0.94f);
            fill.raycastTarget = false;
            // As on the context panel, the card's own invisible image takes the touch, over exactly the card.
            var touch = _card.gameObject.AddComponent<Image>();
            touch.color = new Color(0f, 0f, 0f, 0f);
            touch.raycastTarget = true;
            _button = _card.gameObject.AddComponent<Button>();
            _button.transition = Selectable.Transition.None;
            _button.targetGraphic = touch;
            _button.onClick.AddListener(Open);
            MapPanelCover.Mark(_card);
            _cover = _card.GetComponent<MapPanelCover>();
            _cover.Passive = true;
            _icon = UiGlass.Icon(_card, "Icon", UiIcons.Destination, UiMetrics.IconNav, MapHudPalette.Cyan, unit);
            _title = UiGlass.Label(_card, "Title", UiType.Section, unit);
            _title.alignment = TextAnchor.MiddleLeft;
            _title.color = MapHudPalette.Ink;
            _detail = UiGlass.Label(_card, "Detail", UiType.Label, unit);
            _detail.alignment = TextAnchor.MiddleLeft;
            _track = UiGlass.Plate(_card, "Track", MapHudPalette.Well, LineHeight * 0.5f, unit, false);
            _fill = UiGlass.Plate(_track.transform, "Fill", MapHudPalette.Cyan, LineHeight * 0.5f, unit, false);
            _fill.rectTransform.anchorMin = Vector2.zero;
            _fill.rectTransform.offsetMin = Vector2.zero;
            _fill.rectTransform.offsetMax = Vector2.zero;
            _chevron = UiGlass.Icon(_card, "Chevron", UiIcons.StepNext, UiMetrics.IconRow, MapHudPalette.InkMuted, unit);
            _card.gameObject.SetActive(false);
        }
    }
}
