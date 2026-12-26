using System;
using System.Collections.Generic;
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
    /// The road report (owner, 26 Dec, "Yol durumu"): a small glass card under the top bar, at the right, says how many
    /// events lie on the way of the player's trucks. A tap opens the list in its place: the player's own way first, with
    /// the trucks an event touches and what it costs them, then the other roads, each with when it ends. The map stays in
    /// sight beside it and a tap on a line brings that event into view. Everything shown is getMyRoadEvents and the
    /// deliveries as they were read; nothing is sent. The card steps aside for panels, strips and the first run as the
    /// "Next goal" card does.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapRoadTrafficCard : MonoBehaviour
    {
        public const string ObjectName = "MapRoadTrafficCard";

        const float LookSeconds = 0.5f;
        const float Height = 44f;
        const float MinWidth = 132f;
        const float MaxWidth = 220f;
        const float Pad = 10f;
        const float Gap = 8f;
        const float CardPicture = 30f;
        const float ListWidth = 310f;
        const float HeadHeight = 40f;
        const float SectionHeight = 22f;
        const float RowHeight = 46f;
        const float TruckLine = 16f;
        const float RowGap = 4f;
        const float RowPicture = 36f;
        const int MaxFramed = 24;

        /// <summary>One line of the open list.</summary>
        sealed class Row
        {
            public MapRoadReportRow Data;
            public Text Sub;
            public long Bucket;
            public string Tail;
        }

        MapCommandShell _shell;
        RectTransform _card;
        MapPanelCover _cover;
        Image _icon;
        Image _picture;
        Text _title;
        Text _detail;
        Button _button;

        RectTransform _panel;
        RectTransform _content;
        ScrollRect _scroll;
        Button _close;
        Rect _panelRect;
        readonly List<Row> _rows = new List<Row>(32);
        readonly List<Text> _labels = new List<Text>(96);
        readonly List<Button> _taps = new List<Button>(32);

        List<MapRoadReportRow> _report = new List<MapRoadReportRow>();
        int _version = -1;
        int _mine;
        bool _driving;
        bool _open;
        bool _dirty = true;
        bool _placedOnce;
        float _look;
        float _unit;
        float _width;
        float _height;
        float _lift;
        Rect _safe;
        readonly Vector2[] _points = new Vector2[MaxFramed];
        MapCameraRig _rig;

        /// <summary>Tests replace what hides the card; null asks the screen.</summary>
        internal Func<bool> BlockedForTests;

        internal bool Showing => _card != null && _card.gameObject.activeSelf;
        internal bool ListOpen => _panel != null && _panel.gameObject.activeSelf;
        internal string TitleText => _title != null ? _title.text : "";
        internal string DetailText => _detail != null ? _detail.text : "";
        internal Text[] CardTexts => new[] { _title, _detail };
        internal IReadOnlyList<Text> ListTexts => _labels;
        internal IReadOnlyList<MapRoadReportRow> Report => _report;
        internal IReadOnlyList<Button> RowButtons => _taps;
        internal Button Button => _button;
        internal Button CloseButton => _close;
        internal RectTransform CardRect => _card;
        internal RectTransform PanelRect => _panel;
        internal ScrollRect Scroll => _scroll;

        public static MapRoadTrafficCard Attach(MapCommandShell shell)
        {
            var found = shell.transform.Find(ObjectName);
            if (found != null)
                return found.GetComponent<MapRoadTrafficCard>();
            var item = new GameObject(ObjectName, typeof(RectTransform)) { hideFlags = HideFlags.DontSave };
            item.transform.SetParent(shell.transform, false);
            var card = item.AddComponent<MapRoadTrafficCard>();
            card._shell = shell;
            return card;
        }

        void OnEnable()
        {
            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
            _look = 0f;
            _version = -1;
            _dirty = true;
        }

        void OnDisable()
        {
            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
            _open = false;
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
            if (Application.isPlaying && _placedOnce)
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

            var blocked = BlockedForTests != null ? BlockedForTests() : Blocked();
            // Another panel or screen took over: the list does not wait under it.
            if (_open && (blocked || _report.Count == 0))
                Show(false);
            var show = _report.Count > 0 && !_open && !blocked;
            if ((show || _open) && _dirty)
                Paint();
            if (_card != null && _card.gameObject.activeSelf != show)
                _card.gameObject.SetActive(show);
        }

        /// <summary>Twice a second: reads what the stores hold; rebuilt only when that changed.</summary>
        void Look()
        {
            if (_version != MapRoadEventsStore.Version)
            {
                _version = MapRoadEventsStore.Version;
                var snapshot = MapRoadEventsStore.Current;
                _report = MapRoadReport.Build(snapshot.Status == MapRoadEventsStatus.Ready ? snapshot.Events : null);
                _mine = 0;
                for (var i = 0; i < _report.Count; i++)
                    _mine += _report[i].Mine ? 1 : 0;
                _dirty = true;
            }

            var driving = Driving();
            if (driving != _driving)
            {
                _driving = driving;
                _dirty = true;
            }

            if (!_open)
                return;
            for (var i = 0; i < _rows.Count; i++)
            {
                if (_rows[i].Data.HasEnd && _rows[i].Bucket != Bucket(_rows[i].Data))
                    WriteSub(_rows[i]);
            }
        }

        static bool Driving()
        {
            var items = MapDispatch.Road.Items;
            for (var i = 0; items != null && i < items.Length; i++)
            {
                if (items[i].Lifecycle == MapRoadLifecycle.Active && !items[i].ArrivalReady)
                    return true;
            }

            return false;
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
                || MapPanelCover.AnyOpen(gameObject.scene, _open && _panel != null ? _panel.GetComponent<MapPanelCover>() : _cover);
        }

        /// <summary>The card's tap and the list's cross.</summary>
        internal void Toggle()
        {
            Show(!_open);
        }

        void Show(bool open)
        {
            if (_open == open)
                return;
            _open = open;
            _dirty = true;
            if (Application.isPlaying)
                UiSoundPlayer.Play(this, open ? UiSoundCue.PanelOpen : UiSoundCue.PanelClose);
            if (!open && _panel != null)
                _panel.gameObject.SetActive(false);
        }

        void Paint()
        {
            _dirty = false;
            if (_card == null)
                Build(_unit);
            var culture = LocaleService.CurrentCulture;
            _title.text = Line(OpsContent.TrafficTitle);
            _detail.text = _mine > 0
                ? With(OpsContent.TrafficMine, _mine, culture)
                : _driving ? Line(OpsContent.TrafficClear) : With(OpsContent.TrafficCount, _report.Count, culture);
            _detail.color = _mine > 0 ? MapHudPalette.Warn : _driving ? MapHudPalette.Cyan : MapHudPalette.InkSecondary;
            var picture = _mine > 0 ? MapDispatchCopy.EventPicture(_report[0].Type) : null;
            _picture.gameObject.SetActive(picture != null);
            _icon.gameObject.SetActive(picture == null);
            if (picture != null)
            {
                _picture.sprite = picture;
                _picture.color = MapDispatchCopy.EventPictureTint(_report[0].Type);
            }

            Layout();
            if (_open)
                BuildList(culture);
            // The tables may still be loading: written again with the next frame.
            if (_title.text.Length == 0)
                _dirty = true;
        }

        void Layout()
        {
            var point = UiScale.Screen(_height);
            var screenSafe = Rect.MinMaxRect(_safe.xMin, _safe.yMin - _lift, _safe.xMax, _safe.yMax);
            MapPlayArea.Chrome(_width, _height, screenSafe, point, out var top, out var tabBar);
            const float textX = Pad + CardPicture + Gap;
            _title.fontSize = UiType.Section.FontSize(_unit);
            _detail.fontSize = UiType.Label.FontSize(_unit);
            var words = Mathf.Max(_title.preferredWidth, _detail.preferredWidth) / _unit + 2f;
            var width = Mathf.Clamp(textX + words + Pad, MinWidth, MaxWidth);
            var edge = _safe.xMax - UiMetrics.Edge * point;
            var under = top.yMin - 4f * point;
            MapManagementLayout.Place(_card, new Rect(edge - width * point, under - Height * point, width * point, Height * point), _safe, point / _unit);
            Set((RectTransform)_icon.transform, Pad + (CardPicture - UiMetrics.IconNav) * 0.5f, (Height - UiMetrics.IconNav) * 0.5f, UiMetrics.IconNav, UiMetrics.IconNav);
            Set(_picture.rectTransform, Pad, (Height - CardPicture) * 0.5f, CardPicture, CardPicture);
            Set(_title.rectTransform, textX, 6f, width - textX - Pad, 17f);
            Set(_detail.rectTransform, textX, 22f, width - textX - Pad, 15f);
            MapTextFit.Line(_title, _title.text, UiType.Section.FontSize(_unit), Mathf.RoundToInt(12f * _unit));
            MapTextFit.Line(_detail, _detail.text, UiType.Label.FontSize(_unit), Mathf.RoundToInt(11f * _unit));
            _title.verticalOverflow = _detail.verticalOverflow = VerticalWrapMode.Overflow;

            // The list goes down to the tab bar; the strips never share the map with it.
            var bottom = tabBar.yMax + Gap * point;
            var listW = Mathf.Min(ListWidth * point, _safe.width * 0.5f);
            _panelRect = Rect.MinMaxRect(edge - listW, Mathf.Min(bottom, under - 120f * point), edge, under);
        }

        void BuildList(CultureInfo culture)
        {
            var point = UiScale.Screen(_height);
            var at = _scroll != null && _panel.gameObject.activeSelf ? _content.anchoredPosition.y : 0f;
            if (_panel != null)
                Discard(_panel.gameObject);
            _rows.Clear();
            _labels.Clear();
            _taps.Clear();
            _panel = UiGlass.Panel(transform, "RoadReport", _unit, out var fill);
            fill.raycastTarget = true;
            fill.color = new Color(MapHudPalette.Glass.r, MapHudPalette.Glass.g, MapHudPalette.Glass.b, 0.97f);
            MapPanelCover.Mark(_panel);
            MapManagementLayout.Place(_panel, _panelRect, _safe, point / _unit);
            var w = _panelRect.width / point;
            var h = _panelRect.height / point;

            var title = Label(_panel, "Title", UiType.CardTitleStrong, Line(OpsContent.TrafficTitle));
            Set(title.rectTransform, Pad + 2f, 0f, w - Pad * 3f - UiMetrics.IconButtonBox, HeadHeight);
            Fit(title, UiType.CardTitleStrong, 13f);
            _close = UiButtons.Icon(_panel, "RoadReportClose", UiIcons.Close, _unit);
            _close.onClick.AddListener(Toggle);
            Set((RectTransform)_close.transform, w - Pad - UiMetrics.IconButtonBox, (HeadHeight - UiMetrics.IconButtonBox) * 0.5f, UiMetrics.IconButtonBox, UiMetrics.IconButtonBox);

            var view = OverlayWidgets.Node(_panel, "List");
            Set(view, Pad, HeadHeight, w - Pad * 2f, h - HeadHeight - Pad);
            view.gameObject.AddComponent<RectMask2D>();
            var hit = view.gameObject.AddComponent<Image>();
            hit.color = OverlayWidgets.Clear;
            _content = OverlayWidgets.Node(view, "Rows");
            var y = 0f;
            var inner = w - Pad * 2f;
            for (var i = 0; i < _report.Count; i++)
            {
                if (i == 0 ? _mine > 0 || _driving : i == _mine)
                    y = Section(_report[i].Mine ? OpsContent.TrafficMineHead : OpsContent.TrafficOtherHead, y, inner);
                y = Add(_report[i], y, inner, culture);
            }

            Set(_content, 0f, 0f, inner, Mathf.Max(1f, y - RowGap));
            _scroll = view.gameObject.AddComponent<ScrollRect>();
            _scroll.viewport = view;
            _scroll.content = _content;
            _scroll.horizontal = false;
            _scroll.vertical = y - RowGap > h - HeadHeight - Pad + 0.5f;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 24f;
            var most = Mathf.Max(0f, (y - RowGap - (h - HeadHeight - Pad)) * _unit);
            _content.anchoredPosition = new Vector2(0f, Mathf.Clamp(at, 0f, most));
            _panel.gameObject.SetActive(true);
        }

        float Section(string key, float y, float width)
        {
            var label = Label(_content, "Section", UiType.Label, Line(key));
            label.color = MapHudPalette.InkMuted;
            Set(label.rectTransform, 2f, y + (y > 0f ? 4f : 0f), width - 4f, SectionHeight - 4f);
            Fit(label, UiType.Label, 11f);
            return y + SectionHeight + (y > 0f ? 4f : 0f);
        }

        float Add(MapRoadReportRow data, float y, float width, CultureInfo culture)
        {
            var trucks = data.Mine ? Trucks(data) : "";
            var height = RowHeight + (trucks.Length > 0 ? TruckLine : 0f);
            var plate = UiGlass.Plate(_content, "Event", data.Mine ? MapHudPalette.CyanFill : MapHudPalette.CardGlass, UiMetrics.RadiusCard, _unit, true);
            Set(plate.rectTransform, 0f, y, width, height);
            var tap = plate.gameObject.AddComponent<Button>();
            tap.targetGraphic = plate;
            tap.onClick.AddListener(() => ShowOnMap(data));
            _taps.Add(tap);
            var picture = OverlayWidgets.Image(plate.transform, "Picture", MapDispatchCopy.EventPictureTint(data.Type), false, false);
            picture.sprite = MapDispatchCopy.EventPicture(data.Type);
            picture.preserveAspect = true;
            Set(picture.rectTransform, 5f, (height - RowPicture) * 0.5f, RowPicture, RowPicture);

            var x = 5f + RowPicture + Gap;
            var extra = Extra(data, culture);
            var extraW = 0f;
            if (extra.Length > 0)
            {
                var cost = Label(plate.transform, "Extra", UiType.Label, extra);
                cost.alignment = TextAnchor.MiddleRight;
                cost.color = data.ExtraMs < 0 ? MapHudPalette.Cyan : data.Mine ? MapHudPalette.Warn : MapHudPalette.InkSecondary;
                extraW = Mathf.Ceil(cost.preferredWidth / _unit) + 2f;
                Set(cost.rectTransform, width - 8f - extraW, 5f, extraW, 18f);
                extraW += 6f;
            }

            var name = Label(plate.transform, "Name", UiType.Section, Name(data));
            name.color = MapHudPalette.Ink;
            Set(name.rectTransform, x, 5f, width - x - 8f - extraW, 18f);
            Fit(name, UiType.Section, 11f);
            var row = new Row { Data = data, Tail = data.EdgeIds.Count > 1 ? With(OpsContent.TrafficRoads, data.EdgeIds.Count, culture) : "" };
            row.Sub = Label(plate.transform, "Sub", UiType.Label, "");
            row.Sub.color = MapHudPalette.InkSecondary;
            Set(row.Sub.rectTransform, x, 23f, width - x - 8f, 16f);
            _rows.Add(row);
            WriteSub(row);
            if (trucks.Length > 0)
            {
                var icon = UiGlass.Icon(plate.transform, "TruckIcon", UiIcons.Truck, 13f, MapHudPalette.Cyan, _unit);
                Set((RectTransform)icon.transform, x, 40f + 1.5f, 13f, 13f);
                var who = Label(plate.transform, "Trucks", UiType.Label, trucks);
                who.color = MapHudPalette.Ink;
                Set(who.rectTransform, x + 18f, 40f, width - x - 26f, 16f);
                Fit(who, UiType.Label, 11f);
            }

            return y + height + RowGap;
        }

        /// <summary>"Kar · 4 yol · 1 sa 20 dk sonra biter"; written again when its minute changes.</summary>
        void WriteSub(Row row)
        {
            var culture = LocaleService.CurrentCulture;
            row.Bucket = row.Data.HasEnd ? Bucket(row.Data) : 0L;
            var ends = "";
            if (row.Data.HasEnd)
            {
                var left = row.Data.EndsAtUtc - MapRoadMoments.ServerNow;
                ends = row.Bucket <= 0L
                    ? Line(OpsContent.TrafficEndsSoon)
                    : MapDispatchCopy.Format(Line(OpsContent.TrafficEnds), MapCountdownCopy.Short(left, culture, Line), culture);
            }

            row.Sub.text = MapDispatchCopy.Join(MapDispatchCopy.Join(Line(MapDispatchCopy.EventKey(row.Data.Type)), row.Tail), ends);
            Fit(row.Sub, UiType.Label, 10.5f);
        }

        static long Bucket(MapRoadReportRow data)
        {
            return MapCountdownCopy.Bucket(data.EndsAtUtc - MapRoadMoments.ServerNow);
        }

        /// <summary>"Bolu Dağı", "Düzce – Bolu", or for a weather that is not on the way "Bolu çevresi".</summary>
        static string Name(MapRoadReportRow data)
        {
            var area = data.AreaCityId.Length > 0 && !(data.Mine && data.Lead.OnMyRoute && !data.Several) ? MapRoadEventChip.Area(data.AreaCityId) : "";
            return area.Length > 0 ? area : MapRoadEventChip.Place(data.Lead.PlaceKey, data.Lead.EdgeId);
        }

        static string Extra(MapRoadReportRow data, CultureInfo culture)
        {
            if (data.ExtraMs == ClientRouteDelay.NoExtraMs)
                return "";
            var time = MapRoadMomentCopy.Time(data.ExtraMs, culture);
            return data.Several && time.Length > 0 ? MapDispatchCopy.Format(Line(OpsContent.TrafficUpTo), time, culture) : time;
        }

        static string Trucks(MapRoadReportRow data)
        {
            var text = "";
            for (var i = 0; i < data.DeliveryIds.Count; i++)
            {
                if (MapDispatch.Road.TryGet(data.DeliveryIds[i], out var item))
                    text = text.Length == 0 ? MapRoadMomentCopy.Truck(item.TruckId, Line) : text + ", " + MapRoadMomentCopy.Truck(item.TruckId, Line);
            }

            return text;
        }

        /// <summary>The map brings the event into its open part beside the list. Sends nothing.</summary>
        void ShowOnMap(MapRoadReportRow data)
        {
            var count = 0;
            for (var i = 0; i < data.EdgeIds.Count && count < MaxFramed; i++)
            {
                if (MapRoadEventLayer.TryPlace(data.EdgeIds[i], out var at))
                    _points[count++] = at;
            }

            if (count == 0)
                return;
            if (_rig == null)
                _rig = FindAnyObjectByType<MapCameraRig>();
            if (_rig != null)
                _rig.FramePoints(_points, count, OpenMap);
        }

        internal Rect OpenMap
        {
            get
            {
                var edge = 40f * UiScale.Screen(_height);
                return Rect.MinMaxRect(_safe.xMin + edge, _panelRect.yMin + edge * 0.5f, Mathf.Max(_safe.xMin + edge + 1f, _panelRect.xMin - edge), _panelRect.yMax - edge * 0.5f);
            }
        }

        static string Line(string key)
        {
            return string.IsNullOrEmpty(key) ? "" : MapDispatchCard.Resolve(key) ?? "";
        }

        static string With(string key, int count, CultureInfo culture)
        {
            return MapDispatchCopy.Format(Line(key), count.ToString(culture), culture);
        }

        Text Label(Transform parent, string name, UiTextStyle style, string text)
        {
            var label = UiGlass.Label(parent, name, style, _unit);
            label.alignment = TextAnchor.MiddleLeft;
            label.text = text;
            _labels.Add(label);
            return label;
        }

        void Fit(Text label, UiTextStyle style, float floorPoints)
        {
            var size = style.FontSize(_unit);
            MapTextFit.Line(label, label.text, size, Mathf.Min(size, Mathf.RoundToInt(floorPoints * _unit)));
            label.verticalOverflow = VerticalWrapMode.Overflow;
        }

        void Set(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x * _unit, -y * _unit);
            rect.sizeDelta = new Vector2(Mathf.Max(1f, width) * _unit, height * _unit);
        }

        static void Discard(GameObject item)
        {
            if (Application.isPlaying)
            {
                item.SetActive(false);
                Destroy(item);
            }
            else
            {
                DestroyImmediate(item);
            }
        }

        void Build(float unit)
        {
            _unit = unit;
            if (_card != null)
                Discard(_card.gameObject);
            if (_panel != null)
                Discard(_panel.gameObject);
            _panel = null;
            _scroll = null;
            OverlayWidgets.Stretch((RectTransform)transform);
            _card = UiGlass.Chip(transform, "RoadReportCard", unit, UiMetrics.RadiusCard, out var fill);
            // Denser than the bar's glass, as the goal card: the coast and the roads never disturb the small text.
            fill.color = new Color(MapHudPalette.Glass.r, MapHudPalette.Glass.g, MapHudPalette.Glass.b, 0.94f);
            fill.raycastTarget = false;
            var touch = _card.gameObject.AddComponent<Image>();
            touch.color = new Color(0f, 0f, 0f, 0f);
            touch.raycastTarget = true;
            _button = _card.gameObject.AddComponent<Button>();
            _button.transition = Selectable.Transition.None;
            _button.targetGraphic = touch;
            _button.onClick.AddListener(Toggle);
            MapPanelCover.Mark(_card);
            _cover = _card.GetComponent<MapPanelCover>();
            _cover.Passive = true;
            _icon = UiGlass.Icon(_card, "Icon", UiIcons.Road, UiMetrics.IconNav, MapHudPalette.Cyan, unit);
            _picture = OverlayWidgets.Image(_card, "Picture", Color.white, false, false);
            _picture.preserveAspect = true;
            _title = UiGlass.Label(_card, "Title", UiType.Section, unit);
            _title.alignment = TextAnchor.MiddleLeft;
            _title.color = MapHudPalette.Ink;
            _detail = UiGlass.Label(_card, "Detail", UiType.Label, unit);
            _detail.alignment = TextAnchor.MiddleLeft;
            _card.gameObject.SetActive(false);
        }
    }
}
