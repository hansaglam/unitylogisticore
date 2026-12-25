using System;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// The road decision strip (Görev 9, design §6.2b): glass above the tab bar with the event ahead of a truck ("Bolu
    /// Dağı · Kar", "06 LX 001 · girişine 3 dk"), "Devam et" (sends nothing) and "Rotayı değiştir" (one
    /// <see cref="MapDispatch.TryReroute"/>, never repeated) with what each does to the arrival and the costs, as the
    /// backend sent it. Without a route that avoids the event, or without a change left, it only tells. It waits behind
    /// every open panel, the guide and the first run (<see cref="Blocked"/>). <see cref="MapRoadDecisions"/> decides
    /// when it asks. The copy is rebuilt when a read or a shown minute changes; a frame allocates nothing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapRoadDecisionStrip : MonoBehaviour
    {
        public const string ObjectName = "MapRoadDecisionStrip";
        public const int MaxOptions = 3;

        const float MaxWidth = 700f;
        const float InfoWidth = 440f;
        const float Pad = 10f;
        const float Gap = 8f;
        const float ButtonHeight = 40f;
        const float CaptionHeight = 15f;
        const float ContinueWidth = 232f;
        const float ContinueWidthNarrow = 196f;
        const float RerouteWidth = 196f;
        const float ChipHeight = 26f;

        /// <summary>Under this width beside the buttons the place's name would be cut: the words go above them (4:3 tablets).</summary>
        /// <summary>The event's picture beside the words, points.</summary>
        const float Picture = 42f;

        const float MinTextWidth = 176f;

        RectTransform _root;
        RectTransform _card;
        MapPanelCover _cover;
        Image _icon;
        Text _title;
        Text _sub;
        Text _info;
        Button _show;
        Image _showIcon;
        Button _continue;
        Text _continueCaption;
        Button _reroute;
        Text _rerouteCaption;
        Button _close;
        readonly Button[] _chips = new Button[MaxOptions];
        readonly Image[] _chipFaces = new Image[MaxOptions];
        readonly Text[] _chipLabels = new Text[MaxOptions];

        MapRoadDecision _decision;
        bool _has;
        int _picked;
        bool _dirty = true;
        long _enterBucket;
        long _arrivalBucket;
        DateTime _arrivalUtc;
        bool _hasArrival;
        long _stayBucket;
        DateTime _stayUtc;
        bool _hasStay;
        float _poll;
        float _unit;
        float _width;
        float _height;
        Rect _safe;

        /// <summary>Tests replace what blocks the strip; null asks the screen.</summary>
        internal Func<bool> BlockedForTests;

        internal bool Showing => _card != null && _card.gameObject.activeSelf;
        internal MapRoadDecision Decision => _decision;
        internal string TitleText => _title.text;
        internal string SubText => _sub.text;
        internal string InfoText => _info.gameObject.activeSelf ? _info.text : "";
        internal Button ContinueButton => _continue;
        internal Button RerouteButton => _reroute;
        internal Button CloseButton => _close;
        internal Button ShowButton => _show;
        internal Text TitleLabel => _title;
        internal string ContinueCaption => _continueCaption.text;
        internal string RerouteCaption => _rerouteCaption.text;
        internal Button Chip(int index) => _chips[index];
        internal RectTransform CardRect => _card;

        public static MapRoadDecisionStrip Attach(Transform parent)
        {
            var found = parent.Find(ObjectName);
            if (found != null)
                return found.GetComponent<MapRoadDecisionStrip>();
            var item = new GameObject(ObjectName, typeof(RectTransform)) { hideFlags = HideFlags.DontSave };
            item.transform.SetParent(parent, false);
            return item.AddComponent<MapRoadDecisionStrip>();
        }

        static MapRoadDecisionStrip _current;

        // EditMode tests build the strip without entering Play mode, where OnEnable does not run.
        internal static void UseForTests(MapRoadDecisionStrip strip) => _current = strip;

        readonly Vector2[] _eventPoint = new Vector2[1];
        MapCameraRig _rig;

        /// <summary>The strip's screen rectangle while it shows in <paramref name="scene"/>: an event icon under it hides (owner, 22 Dec). No allocation.</summary>
        internal static bool TryCovered(UnityEngine.SceneManagement.Scene scene, float width, float height, out Rect rect)
        {
            rect = default;
            return _current != null && _current.Showing && _current.gameObject.scene == scene
                && _current._cover.TryScreenRect(width, height, out rect);
        }

        void OnEnable()
        {
            _current = this;
            MapDispatch.Changed += MarkDirty;
            MapDispatchDemo.Changed += MarkDirty;
            MapRoadDeliveriesRead.Applied += MarkDirty;
            MapRoadEventsStore.Changed += MarkDirty;
            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
            _dirty = true;
        }

        void OnDisable()
        {
            if (_current == this)
                _current = null;
            MapDispatch.Changed -= MarkDirty;
            MapDispatchDemo.Changed -= MarkDirty;
            MapRoadDeliveriesRead.Applied -= MarkDirty;
            MapRoadEventsStore.Changed -= MarkDirty;
            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        }

        void MarkDirty()
        {
            _dirty = true;
        }

        void OnLocaleChanged(UnityEngine.Localization.Locale locale)
        {
            _dirty = true;
        }

        /// <summary>
        /// The screen's size and safe area changed. <paramref name="safe"/> is the shell's own origin; the shell raises
        /// it above the tab bar by <paramref name="lift"/>, which is taken back when the tab bar is looked for.
        /// </summary>
        public void Place(float width, float height, Rect safe, float lift = 0f)
        {
            _lift = lift;
            _width = width;
            _height = height;
            _safe = safe.width < 1f || safe.height < 1f ? new Rect(0f, 0f, width, height) : safe;
            var unit = UiScale.Unit(height, MapHudLayout.CanvasScale(width, height));
            // The card is built with its first event: a map without one carries no extra touch surface.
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
            _poll += Time.unscaledDeltaTime;
            if (_poll >= 1f)
            {
                _poll = 0f;
                if (_has && CountdownChanged())
                    _dirty = true;
            }

            Refresh();
        }

        /// <summary>Shows, hides or repaints the strip for what is known now (tests call it).</summary>
        internal void Refresh()
        {
            if (!_placedOnce)
                return;
            if (_dirty)
            {
                _dirty = false;
                Find();
            }

            if (_card == null)
                return;
            var show = _has && !IsBlocked();
            if (show && !_card.gameObject.activeSelf)
                MapRoadDecisions.MarkShown(_decision);
            if (_card.gameObject.activeSelf != show)
                _card.gameObject.SetActive(show);
        }

        void Find()
        {
            if (_has && MapDispatch.Phase == MapDispatchPhase.Done && MapDispatch.Action == MapDispatchAction.Reroute
                && MapDispatch.Target == _decision.DeliveryId && _sent)
            {
                MapRoadDecisions.Rerouted(_decision.DeliveryId);
                _sent = false;
            }

            var before = _decision;
            _has = MapRoadDecisions.TryFind(MapDispatch.Road, MapRoadEventsStore.Current, ServerNow, out _decision);
            if (!_has)
                return;
            if (before.DeliveryId != _decision.DeliveryId || before.Upcoming.EventId != _decision.Upcoming.EventId)
            {
                _picked = 0;
                _sent = false;
            }

            if (_picked >= _decision.Options.Length)
                _picked = 0;
            Paint();
        }

        bool _sent;
        bool _saysWhy;
        bool _placedOnce;
        float _lift;

        /// <summary>The demo plays the server, so its trucks run on its clock.</summary>
        static DateTime ServerNow => MapDispatch.Demo ? MapDispatchDemo.UtcNow : ClientServerClock.UtcNow;

        bool CountdownChanged()
        {
            return Bucket(_decision.Upcoming.EnterAtUtc) != _enterBucket || (_hasArrival && Bucket(_arrivalUtc) != _arrivalBucket)
                || (_hasStay && Bucket(_stayUtc) != _stayBucket);
        }

        static long Bucket(DateTime utc)
        {
            return MapCountdownCopy.Bucket(utc - ServerNow);
        }

        bool IsBlocked()
        {
            return BlockedForTests != null ? BlockedForTests() : Blocked(this);
        }

        /// <summary>
        /// Something has the player's attention: an open panel, dialog or result (<see cref="MapPanelCover"/>), the
        /// guide, the headquarters screen, or a first-run step on its way. The arrival strip is no such thing: a reward
        /// waits, this question does not, so it gives way (<see cref="MapArrivalStrip"/>).
        /// </summary>
        static bool Blocked(MapRoadDecisionStrip strip)
        {
            return MapGestures.FirstRunHoldsTaps
                || AppTutorial.AnyOpen
                || MapHeadquartersPanel.AnyOpen
                || MapPanelCover.AnyOpen(strip.gameObject.scene, strip._cover, MapArrivalStrip.CurrentCover);
        }

        internal void Continue()
        {
            if (!_has)
                return;
            if (!_decision.InfoOnly)
                AppAnalytics.Events.RoadDecision(_decision.Type.ToString(), false, false);
            MapRoadDecisions.Close(_decision);
            _dirty = true;
            Refresh();
        }

        /// <summary>
        /// A tap on the place's name: the map brings the event into its open part above the strip. Only a tap moves the
        /// camera, never the strip on its own. Nothing is sent.
        /// </summary>
        internal void ShowEvent()
        {
            if (!_has || !MapRoadEventLayer.TryPlace(_decision.Upcoming.EdgeId, out _eventPoint[0]))
                return;
            if (_rig == null)
                _rig = FindAnyObjectByType<MapCameraRig>();
            if (_rig != null)
                _rig.FramePoints(_eventPoint, 1, OpenMap);
        }

        /// <summary>The map between the top band and the strip, in screen pixels, with room for an icon at its edges.</summary>
        internal Rect OpenMap
        {
            get
            {
                var point = UiScale.Screen(_height);
                var screenSafe = Rect.MinMaxRect(_safe.xMin, _safe.yMin - _lift, _safe.xMax, _safe.yMax);
                MapPlayArea.Chrome(_width, _height, screenSafe, point, out var top, out _);
                var edge = 28f * point;
                var bottom = _placed.yMax + edge;
                return Rect.MinMaxRect(_safe.xMin + edge, bottom, _safe.xMax - edge, Mathf.Max(bottom + 1f, top.yMin - edge));
            }
        }

        Rect _placed;

        internal void Reroute()
        {
            if (!_has || _decision.InfoOnly || MapDispatch.Busy)
                return;
            _sent = true;
            if (!MapDispatch.TryReroute(_decision.DeliveryId, _decision.Options[_picked].RouteId))
                _sent = false;
            AppAnalytics.Events.RoadDecision(_decision.Type.ToString(), true, _sent);
            _dirty = true;
            Refresh();
        }

        internal void Pick(int index)
        {
            if (!_has || index < 0 || index >= _decision.Options.Length || MapDispatch.Busy)
                return;
            _picked = index;
            Paint();
        }

        static string Line(string key)
        {
            return string.IsNullOrEmpty(key) ? "" : MapDispatchCard.Resolve(key) ?? "";
        }

        void Paint()
        {
            if (_card == null)
                Build(_unit);
            var culture = LocaleService.CurrentCulture;
            var upcoming = _decision.Upcoming;
            var options = _decision.Options;
            var busy = MapDispatch.Busy && _sent;
            _icon.sprite = MapDispatchCopy.EventPicture(_decision.Type);
            _icon.color = MapDispatchCopy.EventPictureTint(_decision.Type);
            _title.text = MapDispatchCopy.Join(MapRoadEventChip.Place(upcoming.PlaceKey, upcoming.EdgeId), Line(MapDispatchCopy.EventKey(_decision.Type)));

            _enterBucket = Bucket(upcoming.EnterAtUtc);
            _sub.text = MapDispatchCopy.Format(
                Line(OpsContent.RoadDecisionEnters),
                TruckName(_decision.TruckId),
                MapCountdownCopy.Short(upcoming.EnterAtUtc - ServerNow, culture, Line),
                culture);
            var message = Line(MapDispatch.Phase == MapDispatchPhase.Failed ? MapDispatch.MessageFor(_decision.DeliveryId) : "");
            var delta = DeltaCopy(upcoming.ContinueArrivalDeltaMs, culture);

            var info = _decision.InfoOnly;
            var why = Line(upcoming.ReroutesLeft <= 0 ? OpsContent.RoadDecisionNoneLeft : OpsContent.RoadDecisionNoRoute);
            _info.text = message.Length > 0 ? message : info ? MapDispatchCopy.Join(delta, why) : "";
            _info.color = message.Length > 0 ? MapDispatchCopy.ErrorColor : MapHudPalette.InkSecondary;
            _info.gameObject.SetActive(_info.text.Length > 0);
            // A refusal is a whole sentence: it takes the truck's line too and may wrap.
            _saysWhy = message.Length > 0;
            _sub.gameObject.SetActive(!_saysWhy);
            _close.gameObject.SetActive(info);
            _continue.gameObject.SetActive(!info);
            _reroute.gameObject.SetActive(!info);
            _continueCaption.gameObject.SetActive(!info);
            _rerouteCaption.gameObject.SetActive(!info);
            _hasArrival = false;
            _hasStay = false;
            var chips = options.Length > 1 ? Mathf.Min(options.Length, MaxOptions) : 0;
            for (var i = 0; i < MaxOptions; i++)
            {
                _chips[i].gameObject.SetActive(i < chips);
                if (i >= chips)
                    continue;
                _chipLabels[i].text = Line(MapDispatchCopy.KindKey(options[i].Kind));
                _chipLabels[i].color = i == _picked ? MapHudPalette.Cyan : MapHudPalette.InkSecondary;
                _chipFaces[i].color = i == _picked ? MapHudPalette.CyanFill : MapHudPalette.CardGlass;
            }

            if (!info)
            {
                var option = options[_picked];
                // The same three things under both buttons, each as the backend sent it: nothing is added or compared here.
                var stay = ArrivalCopy(_decision.ExpectedArrivalAt, culture, out _stayUtc, out _stayBucket, out _hasStay);
                stay = MapDispatchCopy.Join(stay, SignedCopy(upcoming.ContinueArrivalDeltaMs, culture));
                _continueCaption.text = MapDispatchCopy.Join(stay, CostsCopy(_decision.Settlement, culture));
                var arrival = ArrivalCopy(option.ExpectedArrivalAt, culture, out _arrivalUtc, out _arrivalBucket, out _hasArrival);
                _rerouteCaption.text = MapDispatchCopy.Join(arrival, CostsCopy(option.Settlement, culture));
                var face = _reroute.GetComponent<UiButtonFace>();
                if (busy)
                {
                    face.Load(Line(OpsContent.RouteSending));
                }
                else
                {
                    face.Enable();
                    face.Label.text = Line(OpsContent.RouteReroute);
                }

                _continue.GetComponent<UiButtonFace>().Label.text = Line(OpsContent.RoadDecisionContinue);
                _continue.interactable = !busy;
            }

            Layout(info, chips);
        }

        static string TruckName(string truckId)
        {
            return MapDispatch.Fleet.TryGet(truckId, out var truck) && !string.IsNullOrEmpty(truck.Plate)
                ? truck.Plate
                : Line(OpsContent.FleetKindTruck);
        }

        static string ArrivalCopy(string iso, System.Globalization.CultureInfo culture, out DateTime utc, out long bucket, out bool has)
        {
            bucket = 0;
            has = MapCountdownCopy.TryUtc(iso, out utc);
            if (!has)
                return "";
            bucket = Bucket(utc);
            return MapCountdownCopy.Arrival(utc - ServerNow, culture, Line);
        }

        static string CostsCopy(MapDeliverySettlement settlement, System.Globalization.CultureInfo culture)
        {
            return settlement.Present
                ? MapDispatchCopy.Format(
                    Line(OpsContent.RoadDecisionCosts),
                    MapDispatchCopy.Money(settlement.TotalOperatingCosts, settlement.Currency, settlement.Scale, culture),
                    culture)
                : "";
        }

        /// <summary>"+54sn": what the event would add if the truck drives on.</summary>
        static string SignedCopy(long ms, System.Globalization.CultureInfo culture)
        {
            return ms == ClientRouteDelay.NoExtraMs || ms == 0
                ? ""
                : (ms < 0 ? "\u2212" : "+") + MapDispatchCopy.Duration(ms < 0 ? -ms : ms, culture);
        }

        static string DeltaCopy(long ms, System.Globalization.CultureInfo culture)
        {
            if (ms == ClientRouteDelay.NoExtraMs || ms == 0)
                return "";
            var time = MapDispatchCopy.Duration(ms < 0 ? -ms : ms, culture);
            return MapDispatchCopy.Format(Line(ms < 0 ? OpsContent.RoadDecisionEarlier : OpsContent.RoadDecisionLater), time, culture);
        }

        void Layout(bool info, int chips)
        {
            var point = UiScale.Screen(_height);
            var u = _unit;
            var screenSafe = Rect.MinMaxRect(_safe.xMin, _safe.yMin - _lift, _safe.xMax, _safe.yMax);
            MapPlayArea.Chrome(_width, _height, screenSafe, point, out _, out var tabBar);
            var width = Mathf.Min((info ? InfoWidth : MaxWidth) * point, _safe.width - UiMetrics.Edge * 2f * point);
            var lines = 18f + 2f + 16f + (_info.gameObject.activeSelf ? 2f + 16f : 0f) + (chips > 0 ? 6f + ChipHeight : 0f);
            var w = width / point;
            var continueWidth = w >= MaxWidth - 0.5f ? ContinueWidth : ContinueWidthNarrow;
            var rerouteWidth = RerouteWidth;
            var text = Pad + Picture + Gap;
            var stacked = !info && w - text - Pad - rerouteWidth - continueWidth - Gap * 2f < MinTextWidth;
            if (stacked)
                continueWidth = rerouteWidth = (w - Pad * 2f - Gap) * 0.5f;
            const float buttons = ButtonHeight + 3f + CaptionHeight;
            var inner = info ? lines : stacked ? lines + Gap + buttons : Mathf.Max(lines, buttons);
            var height = (inner + Pad * 2f) * point;
            var rect = new Rect(_safe.center.x - width * 0.5f, tabBar.yMax + Gap * point, width, height);
            _placed = rect;
            MapManagementLayout.Place(_card, rect, _safe, point / u);

            var right = info
                ? Pad + UiMetrics.IconButtonBox + Gap
                : stacked ? Pad : Pad + rerouteWidth + Gap + continueWidth + Gap;
            var textW = Mathf.Max(1f, w - text - right);
            // Centred against the taller of the two columns.
            var first = stacked ? Pad : Pad + (inner - lines) * 0.5f;
            var y = first;
            Set((RectTransform)_icon.transform, Pad, y - 2f, Picture, Picture);
            var titleW = Mathf.Max(1f, textW - UiMetrics.IconRow - 4f);
            Set(_title.rectTransform, text, y, titleW, 18f);
            y += 20f;
            Set(_sub.rectTransform, text, y, textW, 16f);
            if (!_saysWhy)
                y += 16f;
            if (_info.gameObject.activeSelf)
            {
                if (!_saysWhy)
                    y += 2f;
                var infoH = _saysWhy ? 34f : 16f;
                Set(_info.rectTransform, text, y, textW, infoH);
                y += infoH;
            }

            y += 6f;
            var chipW = chips > 0 ? (textW - (chips - 1) * UiMetrics.GapCards) / chips : 0f;
            for (var i = 0; i < chips; i++)
                Set((RectTransform)_chips[i].transform, text + i * (chipW + UiMetrics.GapCards), y, chipW, ChipHeight);

            Fit(_title, UiType.CardTitleStrong, titleW);
            var shown = Mathf.Min(titleW, MapTextFit.Width(_title, _title.text) / u);
            Set((RectTransform)_showIcon.transform, text + shown + 4f, first + (18f - UiMetrics.IconRow) * 0.5f, UiMetrics.IconRow, UiMetrics.IconRow);
            // The whole left column, the strip's full height (stacked: the words' rows): the chips lie over it.
            Set((RectTransform)_show.transform, 0f, 0f, text + textW, stacked ? Pad + lines + Gap : height / point);
            Fit(_sub, UiType.Secondary, textW);
            _info.horizontalOverflow = _saysWhy ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            if (_saysWhy)
                _info.fontSize = UiType.Secondary.FontSize(_unit);
            else
                Fit(_info, UiType.Secondary, textW);
            if (info)
            {
                Set((RectTransform)_close.transform, w - Pad - UiMetrics.IconButtonBox, Pad, UiMetrics.IconButtonBox, UiMetrics.IconButtonBox);
                return;
            }

            var top = stacked ? Pad + lines + Gap : Pad + (inner - buttons) * 0.5f;
            var rerouteX = w - Pad - rerouteWidth;
            var continueX = rerouteX - Gap - continueWidth;
            Set((RectTransform)_continue.transform, continueX, top, continueWidth, ButtonHeight);
            Set((RectTransform)_reroute.transform, rerouteX, top, rerouteWidth, ButtonHeight);
            Set(_continueCaption.rectTransform, continueX, top + ButtonHeight + 3f, continueWidth, CaptionHeight);
            Set(_rerouteCaption.rectTransform, rerouteX, top + ButtonHeight + 3f, rerouteWidth, CaptionHeight);
            UiButtons.FillHeight(_reroute);
            _continue.GetComponent<UiButtonFace>().FitTouch();
            _reroute.GetComponent<UiButtonFace>().FitTouch();
            Fit(_continueCaption, UiType.Label, continueWidth);
            Fit(_rerouteCaption, UiType.Label, rerouteWidth);
        }

        void Fit(Text label, UiTextStyle style, float widthPoints)
        {
            var size = style.FontSize(_unit);
            var floor = Mathf.Min(size, Mathf.RoundToInt(11f * _unit));
            MapTextFit.Line(label, label.text, size, floor);
            // A line a little taller than its row must not vanish (seen at 1920×1080).
            label.verticalOverflow = VerticalWrapMode.Overflow;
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

            _root = (RectTransform)transform;
            OverlayWidgets.Stretch(_root);
            _card = UiGlass.Panel(_root, "RoadDecisionCard", unit, out var fill);
            fill.raycastTarget = true;
            MapPanelCover.Mark(_card);
            _cover = _card.GetComponent<MapPanelCover>();
            var reachPlate = OverlayWidgets.Image(_card, "RoadDecisionShow", Color.clear, false, true);
            _show = reachPlate.gameObject.AddComponent<Button>();
            _show.transition = Selectable.Transition.None;
            _show.onClick.AddListener(ShowEvent);
            _showIcon = UiGlass.Icon(_card, "ShowIcon", UiIcons.Follow, UiMetrics.IconRow, MapHudPalette.Cyan, unit);
            _icon = UiGlass.Icon(_card, "Icon", UiIcons.RoadEvent, Picture, MapHudPalette.Warn, unit);
            _icon.preserveAspect = true;
            _title = UiGlass.Label(_card, "Title", UiType.CardTitleStrong, unit);
            _sub = UiGlass.Label(_card, "Sub", UiType.Secondary, unit);
            _info = UiGlass.Label(_card, "Info", UiType.Secondary, unit);
            _continue = UiButtons.Secondary(_card, "RoadDecisionContinue", unit);
            _continue.onClick.AddListener(Continue);
            _reroute = UiButtons.Primary(_card, "RoadDecisionReroute", unit);
            _reroute.onClick.AddListener(Reroute);
            _continueCaption = UiGlass.Label(_card, "ContinueCaption", UiType.Label, unit);
            _continueCaption.alignment = TextAnchor.MiddleCenter;
            _continueCaption.color = MapHudPalette.InkSecondary;
            _rerouteCaption = UiGlass.Label(_card, "RerouteCaption", UiType.Label, unit);
            _rerouteCaption.alignment = TextAnchor.MiddleCenter;
            _rerouteCaption.color = MapHudPalette.InkSecondary;
            _close = UiButtons.Icon(_card, "RoadDecisionClose", UiIcons.Close, unit);
            _close.onClick.AddListener(Continue);
            for (var i = 0; i < MaxOptions; i++)
            {
                var index = i;
                _chipFaces[i] = UiGlass.Plate(_card, "RoadDecisionOption" + i, MapHudPalette.CardGlass, UiMetrics.RadiusBadge, unit, true);
                // 26 pt drawn, 44 pt touched.
                var reach = -(UiMetrics.MinTouch - ChipHeight) * 0.5f * unit;
                _chipFaces[i].raycastPadding = new Vector4(0f, reach, 0f, reach);
                _chips[i] = _chipFaces[i].gameObject.AddComponent<Button>();
                _chips[i].targetGraphic = _chipFaces[i];
                _chips[i].onClick.AddListener(() => Pick(index));
                _chipLabels[i] = UiGlass.Label(_chips[i].transform, "Label", UiType.Label, unit);
                _chipLabels[i].alignment = TextAnchor.MiddleCenter;
                OverlayWidgets.Stretch(_chipLabels[i].rectTransform);
            }

            _card.gameObject.SetActive(false);
        }
    }
}
