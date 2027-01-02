using System;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// The arrival strip: glass above the tab bar with the truck the backend says has arrived ("06 LX 001 Antalya'ya
    /// vardı") and the amber "Ödülü al" (<see cref="MapDeliveryClaim.TryClaim"/>, one command). With several rewards
    /// waiting there is one strip, "3 ödül bekliyor", that opens Jobs › Active. It waits behind every open panel, the
    /// guide and the first run, and behind the road decision strip, whose question cannot wait
    /// (<see cref="MapRoadDecisionStrip"/>): the two never show together. A frame allocates nothing.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(10)]
    public sealed class MapArrivalStrip : MonoBehaviour
    {
        const float SolidAlpha = 0.97f;

        /// <summary>The camera waits this long after the player's last pan or zoom before it shows the truck.</summary>
        internal const float RestSeconds = 1.5f;

        public const string ObjectName = "MapArrivalStrip";

        const float MaxWidth = 540f;
        const float Pad = 10f;
        const float Gap = 8f;
        const float ButtonHeight = 43f;
        const float ButtonWidth = 156f;
        const float TitleHeight = 19f;
        const float SubHeight = 17f;

        static MapArrivalStrip _current;

        MapCommandShell _shell;
        RectTransform _card;
        MapPanelCover _cover;
        Image _icon;
        Text _title;
        Text _sub;
        Button _button;
        bool _dirty = true;
        bool _placedOnce;
        float _poll;
        float _unit;
        float _width;
        float _height;
        float _lift;
        Rect _safe;
        Rect _placed;
        MapCameraRig _rig;
        MapGestures _gestures;
        MapRoadDeliveryItem[] _revealedFor;
        bool _reveals;
        readonly Vector2[] _points = new Vector2[8];

        /// <summary>Tests replace what blocks the strip; null asks the screen.</summary>
        internal Func<bool> BlockedForTests;

        internal bool Showing => _card != null && _card.gameObject.activeSelf;
        internal string TitleText => _title != null ? _title.text : "";
        internal string SubText => _sub != null ? _sub.text : "";
        internal Button ActionButton => _button;
        internal RectTransform CardRect => _card;

        /// <summary>The strip in its scene, for the road decision strip that goes before it.</summary>
        internal static MapPanelCover CurrentCover => _current != null ? _current._cover : null;

        /// <summary>The strip in its scene, while it shows; the reward guide stands round its button.</summary>
        internal static MapArrivalStrip Shown => _current != null && _current.Showing ? _current : null;

        public static MapArrivalStrip Attach(MapCommandShell shell)
        {
            var found = shell.transform.Find(ObjectName);
            if (found != null)
                return found.GetComponent<MapArrivalStrip>();
            var item = new GameObject(ObjectName, typeof(RectTransform)) { hideFlags = HideFlags.DontSave };
            item.transform.SetParent(shell.transform, false);
            var strip = item.AddComponent<MapArrivalStrip>();
            strip._shell = shell;
            return strip;
        }

        /// <summary>The strip's screen rectangle while it shows in <paramref name="scene"/>. No allocation.</summary>
        internal static bool TryCovered(UnityEngine.SceneManagement.Scene scene, float width, float height, out Rect rect)
        {
            rect = default;
            return _current != null && _current.Showing && _current.gameObject.scene == scene
                && _current._cover.TryScreenRect(width, height, out rect);
        }

        void OnEnable()
        {
            _current = this;
            MapDeliveryClaim.Changed += MarkDirty;
            // The plates come with the fleet read.
            MapFleetStateRead.Applied += MarkDirty;
            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
            _dirty = true;
        }

        void OnDisable()
        {
            if (_current == this)
                _current = null;
            MapDeliveryClaim.Changed -= MarkDirty;
            MapFleetStateRead.Applied -= MarkDirty;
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

        /// <summary>The same frame as <see cref="MapRoadDecisionStrip.Place"/>.</summary>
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
            _poll += Time.unscaledDeltaTime;
            if (_poll >= 1f)
            {
                _poll = 0f;
                MapDeliveryClaim.Poll();
            }

            Refresh();
            RevealTruck();
        }

        /// <summary>
        /// Once per arrival: the truck and its city slide out from under the strip. Never while the player holds or has
        /// just moved the map, and never again after they move it themselves; the framed view returns when no reward waits.
        /// </summary>
        void RevealTruck()
        {
            var arrived = MapDeliveryClaim.Arrived;
            if (arrived.Length == 0)
            {
                _revealedFor = null;
                if (_reveals && _rig != null)
                    _rig.EndReveal();
                _reveals = false;
                return;
            }

            if (!Showing || ReferenceEquals(_revealedFor, arrived))
                return;
            if (_revealedFor != null && Same(_revealedFor, arrived))
            {
                _revealedFor = arrived;
                return;
            }

            if (_rig == null)
                _rig = FindAnyObjectByType<MapCameraRig>();
            if (_rig == null)
                return;
            if (_gestures == null)
                _gestures = _rig.GetComponent<MapGestures>();
            if ((_gestures != null && _gestures.Held) || Time.unscaledTime - _rig.LastPlayerMove < RestSeconds)
                return;
            _revealedFor = arrived;
            _reveals = true;
            var window = OpenMap;
            var count = Points(arrived, arrived.Length);
            // Trucks too far apart for one view: the first one's place.
            if (count > 0 && !_rig.Reveal(_points, count, window))
                _rig.Reveal(_points, Points(arrived, 1), window);
        }

        static bool Same(MapRoadDeliveryItem[] a, MapRoadDeliveryItem[] b)
        {
            if (a.Length != b.Length)
                return false;
            for (var i = 0; i < a.Length; i++)
            {
                if (a[i].DeliveryId != b[i].DeliveryId)
                    return false;
            }

            return true;
        }

        /// <summary>The first <paramref name="deliveries"/> trucks and the cities they reached, in map units.</summary>
        int Points(MapRoadDeliveryItem[] arrived, int deliveries)
        {
            var count = 0;
            var layer = MapRouteLayer.Current;
            for (var i = 0; i < deliveries && count + 1 < _points.Length; i++)
            {
                if (MapCities.TryGet(arrived[i].DestinationCityId, out var city))
                    _points[count++] = MapProjection.Project(city.Latitude, city.Longitude);
                if (layer != null && layer.TryVehicle(arrived[i].DeliveryId, out var vehicle))
                    _points[count++] = vehicle;
            }

            return count;
        }

        /// <summary>The map between the top band and the strip, in screen pixels, with room for a truck and a name.</summary>
        internal Rect OpenMap
        {
            get
            {
                var point = UiScale.Screen(_height);
                var screenSafe = Rect.MinMaxRect(_safe.xMin, _safe.yMin - _lift, _safe.xMax, _safe.yMax);
                MapPlayArea.Chrome(_width, _height, screenSafe, point, out var top, out _);
                var edge = 24f * point;
                // The truck steps aside from its city's name by up to its own size: leave room for that too.
                var bottom = _placed.yMax + edge * 2f;
                return Rect.MinMaxRect(_safe.xMin + edge, bottom, _safe.xMax - edge, Mathf.Max(bottom + 1f, top.yMin - edge));
            }
        }

        /// <summary>Shows, hides or repaints the strip for what waits now (tests call it).</summary>
        internal void Refresh()
        {
            if (!_placedOnce)
                return;
            var waiting = MapDeliveryClaim.Count > 0;
            if (_dirty)
            {
                _dirty = false;
                if (waiting)
                    Paint();
            }

            if (_card == null)
                return;
            // The truck's open card has the same button: one "collect" at a time.
            var show = waiting && !IsBlocked()
                && !(MapDeliveryClaim.Count == 1 && MapTruckCard.Shows(MapDeliveryClaim.Arrived[0].DeliveryId));
            if (_card.gameObject.activeSelf != show)
                _card.gameObject.SetActive(show);
        }

        bool IsBlocked()
        {
            if (BlockedForTests != null)
                return BlockedForTests();
            return MapGestures.FirstRunHoldsTaps
                || (AppTutorial.AnyOpen && !RewardGuide.OnArrival)
                || MapHeadquartersPanel.AnyOpen
                || MapPanelCover.AnyOpen(gameObject.scene, _cover);
        }

        /// <summary>One reward: collects it. Several: opens the list they wait in.</summary>
        internal void Tap()
        {
            var arrived = MapDeliveryClaim.Arrived;
            if (arrived.Length == 1)
                MapDeliveryClaim.TryClaim(arrived[0].DeliveryId);
            else if (arrived.Length > 1 && _shell != null)
                _shell.OpenJobs(MapJobCategory.Active);
            _dirty = true;
            Refresh();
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
            var arrived = MapDeliveryClaim.Arrived;
            var face = _button.GetComponent<UiButtonFace>();
            if (arrived.Length > 1)
            {
                _title.text = MapDispatchCopy.Format(Line(OpsContent.ClaimWaiting), arrived.Length.ToString(culture), culture);
                _sub.text = Names(arrived);
                _sub.color = UiType.Secondary.Color;
                face.Enable();
                face.Label.text = Line(OpsContent.ClaimShow);
            }
            else
            {
                var item = arrived[0];
                _title.text = MapArrivalCopy.Arrived(MapDispatch.Fleet, item, culture, Line);
                var message = Line(MapDeliveryClaim.MessageFor(item.DeliveryId));
                _sub.text = message.Length > 0 ? message : MapTruckCard.Route(item.OriginCityId, item.DestinationCityId);
                _sub.color = message.Length > 0 ? MapDispatchCopy.ErrorColor : UiType.Secondary.Color;
                MapArrivalCopy.Button(face, item.DeliveryId, Line);
            }

            Layout();
        }

        static string Names(MapRoadDeliveryItem[] arrived)
        {
            var text = "";
            for (var i = 0; i < arrived.Length; i++)
                text = MapDispatchCopy.Join(text, MapArrivalCopy.Truck(MapDispatch.Fleet, arrived[i].TruckId, Line));
            return text;
        }

        void Layout()
        {
            var point = UiScale.Screen(_height);
            var screenSafe = Rect.MinMaxRect(_safe.xMin, _safe.yMin - _lift, _safe.xMax, _safe.yMax);
            MapPlayArea.Chrome(_width, _height, screenSafe, point, out _, out var tabBar);
            var width = Mathf.Min(MaxWidth * point, _safe.width - UiMetrics.Edge * 2f * point);
            var w = width / point;
            const float height = ButtonHeight + Pad * 2f;
            _placed = new Rect(_safe.center.x - width * 0.5f, tabBar.yMax + Gap * point, width, height * point);
            MapManagementLayout.Place(
                _card,
                _placed,
                _safe,
                point / _unit);
            var x = Pad + UiMetrics.IconTitle + Gap;
            var textW = Mathf.Max(1f, w - x - Gap - ButtonWidth - Pad);
            var y = (height - TitleHeight - SubHeight - 2f) * 0.5f;
            Set((RectTransform)_icon.transform, Pad, (height - UiMetrics.IconTitle) * 0.5f, UiMetrics.IconTitle, UiMetrics.IconTitle);
            Set(_title.rectTransform, x, y, textW, TitleHeight);
            Set(_sub.rectTransform, x, y + TitleHeight + 2f, textW, SubHeight);
            Set((RectTransform)_button.transform, w - Pad - ButtonWidth, Pad, ButtonWidth, ButtonHeight);
            UiButtons.FillHeight(_button);
            Fit(_title, UiType.CardTitleStrong);
            Fit(_sub, UiType.Secondary);
            Fit(_button.GetComponent<UiButtonFace>().Label, UiType.ButtonPrimary);
        }

        void Fit(Text label, UiTextStyle style)
        {
            var size = style.FontSize(_unit);
            MapTextFit.Line(label, label.text, size, Mathf.Min(size, Mathf.RoundToInt(12f * _unit)));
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

            OverlayWidgets.Stretch((RectTransform)transform);
            _card = UiGlass.Panel(transform, "ArrivalCard", unit, out var fill);
            fill.raycastTarget = true;
            // The arrived truck often stands right behind the strip: it must not show through the words.
            var glass = fill.color;
            glass.a = Mathf.Max(glass.a, SolidAlpha);
            fill.color = glass;
            // Hidden before it is marked: the road decision strip must not see it open for a moment.
            _card.gameObject.SetActive(false);
            MapPanelCover.Mark(_card);
            _cover = _card.GetComponent<MapPanelCover>();
            _icon = UiGlass.Icon(_card, "Icon", UiIcons.Truck, UiMetrics.IconTitle, MapHudPalette.Cyan, unit);
            _title = UiGlass.Label(_card, "Title", UiType.CardTitleStrong, unit);
            _sub = UiGlass.Label(_card, "Sub", UiType.Secondary, unit);
            _button = UiButtons.Primary(_card, "ArrivalCollect", unit);
            _button.onClick.AddListener(Tap);
        }
    }

    /// <summary>The words every "collect" button and arrival line shares.</summary>
    public static class MapArrivalCopy
    {
        /// <summary>"06 LX 001 Antalya'ya vardı", "06 LX 001 arrived in Antalya".</summary>
        public static string Arrived(MapFleetSnapshot fleet, MapRoadDeliveryItem item, System.Globalization.CultureInfo culture, Func<string, string> line)
        {
            var code = LocaleService.CurrentCode;
            var city = MapCities.TryGet(item.DestinationCityId, out var found) ? MapCities.Name(found, code) : "";
            if (city.Length == 0)
                return MapDispatchCopy.Join(Truck(fleet, item.TruckId, line), line(OpsContent.RouteArrivalReady));
            if (code == LocaleCodes.Turkish)
                city = ToCity(city);
            return MapDispatchCopy.Format(line(OpsContent.ClaimArrived), Truck(fleet, item.TruckId, line), city, culture);
        }

        /// <summary>The backend's plate, else the plain truck word.</summary>
        public static string Truck(MapFleetSnapshot fleet, string truckId, Func<string, string> line)
        {
            return fleet.TryGet(truckId, out var truck) && !string.IsNullOrEmpty(truck.Plate) ? truck.Plate : line(OpsContent.FleetKindTruck);
        }

        /// <summary>A collect button's text and state for <paramref name="deliveryId"/>: ready, or busy with its command.</summary>
        public static void Button(UiButtonFace face, string deliveryId, Func<string, string> line)
        {
            face.Enable();
            face.Label.text = line(OpsContent.ClaimCollect);
            if (MapDeliveryClaim.IsBusy(deliveryId))
                face.Load(line(MapDeliveryClaim.ButtonKey(deliveryId)));
            else
                face.Button.interactable = !MapDeliveryClaim.Busy;
        }

        /// <summary>The Turkish "to" form of a city's name: Ankara'ya, İzmir'e, Muş'a, Kırklareli'ye.</summary>
        public static string ToCity(string name)
        {
            const string back = "aıouâû";
            const string front = "eiöüî";
            for (var i = name.Length - 1; i >= 0; i--)
            {
                var letter = name[i] == 'I' ? 'ı' : name[i] == 'İ' ? 'i' : char.ToLowerInvariant(name[i]);
                var isBack = back.IndexOf(letter) >= 0;
                if (!isBack && front.IndexOf(letter) < 0)
                    continue;
                return name + "'" + (i == name.Length - 1 ? "y" : "") + (isBack ? "a" : "e");
            }

            return name;
        }
    }
}
