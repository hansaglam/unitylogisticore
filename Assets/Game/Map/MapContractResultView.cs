using System.Collections.Generic;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// The delivery result card over the map viewport: reward, trip time and score of a completed
    /// delivery, then continue. Every value comes from the backend's getMyDeliveries row
    /// (<see cref="MapDeliveryResult"/>); a value the backend does not send shows "—".
    ///
    /// It opens by itself when a delivery appears as completed in <see cref="MapRoadDeliveryStore"/>
    /// during the session (the first snapshot after sign-in is only a baseline, so history does not
    /// pop up), one at a time, and from the Contracts panel for a completed contract. It reads only;
    /// it never claims, retries or changes a delivery.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapContractResultView : MonoBehaviour
    {
        public const string RootName = "DeliveryResultRoot";
        public const float RewardMomentSeconds = 0.45f;
        const float RewardStartScale = 0.82f;

        static readonly Color Blocker = new Color(0.01f, 0.03f, 0.05f, 0.55f);
        static readonly Color Surface = new Color(0.027f, 0.055f, 0.094f, 0.97f);

        RectTransform _blocker;
        RectTransform _card;
        Image _icon;
        Text _title;
        Text _route;
        readonly RectTransform[] _tiles = new RectTransform[MapContractResultLayout.TileCount];
        readonly Text[] _tileLabels = new Text[MapContractResultLayout.TileCount];
        readonly Text[] _tileValues = new Text[MapContractResultLayout.TileCount];
        Button _continue;
        Text _continueLabel;
        bool _built;
        bool _open;
        bool _placed;
        Rect _viewport;
        Rect _origin;
        float _width;
        float _height;
        float _scale = 1f;
        MapContractResultLayout.Metrics _metrics;
        MapDeliveryResult _shown;
        float _moment = RewardMomentSeconds;

        readonly HashSet<string> _seen = new HashSet<string>();
        readonly List<string> _pending = new List<string>();
        bool _baseline;
        MapRoadDeliverySnapshot _last;

        public bool IsOpen => _open;
        public MapDeliveryResult Shown => _shown;
        public int PendingCount => _pending.Count;

        internal string TitleText => TextOf(_title);
        internal string RouteText => TextOf(_route);
        internal string ContinueText => TextOf(_continueLabel);
        internal string RewardLabelText => TextOf(_tileLabels[MapContractResultLayout.RewardTile]);
        internal string RewardText => TextOf(_tileValues[MapContractResultLayout.RewardTile]);
        internal string DurationLabelText => TextOf(_tileLabels[MapContractResultLayout.DurationTile]);
        internal string DurationText => TextOf(_tileValues[MapContractResultLayout.DurationTile]);
        internal string ScoreLabelText => TextOf(_tileLabels[MapContractResultLayout.ScoreTile]);
        internal string ScoreText => TextOf(_tileValues[MapContractResultLayout.ScoreTile]);
        internal MapContractResultLayout.Metrics PlacedMetrics => _metrics;
        internal Rect BlockerScreenRect => _open ? _viewport : default;
        internal bool RewardMomentRunning => _moment < RewardMomentSeconds;
        internal float RewardScale => _tileValues[MapContractResultLayout.RewardTile] != null
            ? _tileValues[MapContractResultLayout.RewardTile].rectTransform.localScale.x
            : 1f;
        internal float RewardAlpha => _tileValues[MapContractResultLayout.RewardTile] != null
            ? _tileValues[MapContractResultLayout.RewardTile].color.a
            : 1f;
        internal Text[] Texts => GetComponentsInChildren<Text>(false);
        internal Button ContinueButton => _continue;

        public static MapContractResultView Attach(MapCommandShell shell)
        {
            if (shell == null)
                return null;

            var existing = shell.GetComponentInChildren<MapContractResultView>(true);
            if (existing != null)
                return existing;

            var item = new GameObject(RootName, typeof(RectTransform));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(shell.transform, false);
            var view = item.AddComponent<MapContractResultView>();
            view.BuildIfNeeded();
            return view;
        }

        void Awake()
        {
            BuildIfNeeded();
        }

        void OnEnable()
        {
            BuildIfNeeded();
            MapRoadDeliveriesRead.Applied -= OnDeliveriesApplied;
            MapRoadDeliveriesRead.Applied += OnDeliveriesApplied;
            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
            Observe(MapRoadDeliveryStore.Current);
        }

        void OnDisable()
        {
            MapRoadDeliveriesRead.Applied -= OnDeliveriesApplied;
            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        }

        void OnDeliveriesApplied()
        {
            Observe(MapRoadDeliveryStore.Current);
        }

        void OnLocaleChanged(UnityEngine.Localization.Locale locale)
        {
            if (_open)
                Present();
        }

        void Update()
        {
            if (_open && RewardMomentRunning && Application.isPlaying)
                Tick(Time.unscaledDeltaTime);
        }

        /// <summary>
        /// Watches completed deliveries. The first ready snapshot is the baseline; a delivery that
        /// turns up completed after it opens the card, or waits behind the one already open.
        /// </summary>
        internal void Observe(MapRoadDeliverySnapshot snapshot)
        {
            switch (snapshot.Status)
            {
                case MapRoadDeliveryStatus.Unconfigured:
                    ResetWatch();
                    return;
                case MapRoadDeliveryStatus.Ready:
                case MapRoadDeliveryStatus.Empty:
                    break;
                default:
                    return;
            }

            _last = snapshot;
            var completed = snapshot.Completed;
            if (!_baseline)
            {
                _baseline = true;
                if (completed != null)
                {
                    for (var i = 0; i < completed.Length; i++)
                        _seen.Add(completed[i].DeliveryId);
                }

                return;
            }

            if (completed != null)
            {
                for (var i = 0; i < completed.Length; i++)
                {
                    if (_seen.Add(completed[i].DeliveryId))
                        _pending.Add(completed[i].DeliveryId);
                }
            }

            if (!_open)
                ShowNext();
        }

        /// <summary>Opens the result of a completed delivery the road store knows.</summary>
        public bool ShowDelivery(string deliveryId)
        {
            if (!MapRoadDeliveryStore.Current.TryGetCompleted(deliveryId, out var result)
                && !_last.TryGetCompleted(deliveryId, out result))
                return false;

            _seen.Add(result.DeliveryId);
            _pending.Remove(result.DeliveryId);
            return Show(result);
        }

        public bool Show(MapDeliveryResult result)
        {
            if (!result.IsValid)
                return false;

            BuildIfNeeded();
            _shown = result;
            _open = true;
            _moment = 0f;
            Present();
            Layout();
            ApplyMoment();
            if (!Application.isPlaying)
                FinishRewardMoment();
            return true;
        }

        /// <summary>Closes the card and opens the next completed delivery, if one is waiting.</summary>
        public void Continue()
        {
            Hide();
            ShowNext();
        }

        public void Hide()
        {
            _open = false;
            _shown = default;
            _moment = RewardMomentSeconds;
            SetVisible(false);
        }

        internal void RestartRewardMoment()
        {
            _moment = 0f;
            ApplyMoment();
        }

        internal void FinishRewardMoment()
        {
            _moment = RewardMomentSeconds;
            ApplyMoment();
        }

        internal void Tick(float deltaTime)
        {
            if (!RewardMomentRunning)
                return;
            if (deltaTime > 0f && !float.IsInfinity(deltaTime))
                _moment = Mathf.Min(RewardMomentSeconds, _moment + deltaTime);
            ApplyMoment();
        }

        public void Place(Rect viewport, float screenWidth, float screenHeight, Rect safeArea)
        {
            BuildIfNeeded();
            _viewport = viewport;
            _width = screenWidth;
            _height = screenHeight;
            _origin = safeArea.width < 1f || safeArea.height < 1f
                ? new Rect(0f, 0f, screenWidth, screenHeight)
                : safeArea;
            _scale = MapHudLayout.CanvasScale(screenWidth, screenHeight);
            if (_scale < 0.0001f)
                _scale = 1f;
            _placed = screenWidth >= 1f && screenHeight >= 1f && viewport.width >= 1f && viewport.height >= 1f;
            Layout();
        }

        void ShowNext()
        {
            while (_pending.Count > 0)
            {
                var id = _pending[0];
                _pending.RemoveAt(0);
                if (_last.TryGetCompleted(id, out var result) && Show(result))
                    return;
            }
        }

        void ResetWatch()
        {
            _baseline = false;
            _seen.Clear();
            _pending.Clear();
            _last = default;
            if (_open)
                Hide();
        }

        void Present()
        {
            if (!_open)
                return;

            var culture = LocaleService.CurrentCulture;
            _title.text = Line(OpsContent.Table, OpsContent.ResultTitle);
            _route.text = City(_shown.OriginCityId, OpsContent.JobsOriginUnknown)
                + " → "
                + City(_shown.DestinationCityId, OpsContent.JobsDestinationUnknown);
            _tileLabels[MapContractResultLayout.RewardTile].text = Line(OpsContent.Table, OpsContent.ResultReward);
            _tileLabels[MapContractResultLayout.DurationTile].text = Line(OpsContent.Table, OpsContent.ResultDuration);
            _tileLabels[MapContractResultLayout.ScoreTile].text = Line(OpsContent.Table, OpsContent.ResultScore);
            _tileValues[MapContractResultLayout.RewardTile].text = _shown.RewardText(culture);
            _tileValues[MapContractResultLayout.DurationTile].text = _shown.TripTimeText(culture);
            _tileValues[MapContractResultLayout.ScoreTile].text = _shown.ScoreText();
            _continueLabel.text = Line(OpsContent.Table, OpsContent.ResultContinue);
        }

        void Layout()
        {
            SetVisible(_open && _placed);
            if (!_open || !_placed)
                return;

            transform.SetAsLastSibling();
            var root = (RectTransform)transform;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;

            _metrics = MapContractResultLayout.Evaluate(_viewport, _width, _height);
            var m = _metrics;
            MapManagementLayout.Place(_blocker, _viewport, _origin, _scale);
            MapManagementLayout.Place(_card, m.Card, _origin, _scale);
            PlaceIn(_icon.rectTransform, m.Icon);
            PlaceIn(_title.rectTransform, m.Title);
            PlaceIn(_route.rectTransform, m.Route);
            PlaceIn((RectTransform)_continue.transform, m.Button);

            _title.fontSize = Font(MapContractResultLayout.TitleType);
            _route.fontSize = Font(MapContractResultLayout.RouteType);
            _continueLabel.fontSize = Font(MapContractResultLayout.ButtonType);
            Clip(_title);
            Clip(_route);
            Clip(_continueLabel);

            var pad = 10f * m.Point / _scale;
            for (var i = 0; i < MapContractResultLayout.TileCount; i++)
            {
                var tile = m.Tile(i);
                PlaceIn(_tiles[i], tile);
                var tileH = tile.height / _scale;
                var labelH = tileH * 0.36f;
                var label = _tileLabels[i].rectTransform;
                label.anchorMin = new Vector2(0f, 1f);
                label.anchorMax = new Vector2(1f, 1f);
                label.pivot = new Vector2(0f, 1f);
                label.anchoredPosition = new Vector2(pad, -pad * 0.6f);
                label.sizeDelta = new Vector2(-pad * 2f, labelH);
                var value = _tileValues[i].rectTransform;
                value.anchorMin = new Vector2(0f, 0f);
                value.anchorMax = new Vector2(1f, 0f);
                value.pivot = new Vector2(0f, 0.5f);
                value.sizeDelta = new Vector2(-pad * 2f, tileH - labelH - pad * 0.6f);
                value.anchoredPosition = new Vector2(pad, (tileH - labelH - pad * 0.6f) * 0.5f);
                _tileLabels[i].fontSize = Font(MapContractResultLayout.LabelType);
                _tileValues[i].fontSize = Font(i == MapContractResultLayout.RewardTile
                    ? MapContractResultLayout.RewardType
                    : MapContractResultLayout.ValueType);
                Clip(_tileLabels[i]);
                Clip(_tileValues[i]);
            }
        }

        void ApplyMoment()
        {
            var value = _tileValues[MapContractResultLayout.RewardTile];
            if (value == null)
                return;

            var t = Mathf.Clamp01(_moment / RewardMomentSeconds);
            var eased = 1f - (1f - t) * (1f - t) * (1f - t);
            var scale = Mathf.Lerp(RewardStartScale, 1f, eased);
            value.rectTransform.localScale = new Vector3(scale, scale, 1f);
            var color = value.color;
            color.a = eased;
            value.color = color;
        }

        int Font(float points)
        {
            return MapContractResultLayout.CanvasFont(points, _metrics.Point, _scale);
        }

        /// <summary>Places a card child at a screen-pixel rect, relative to the card's bottom-left.</summary>
        void PlaceIn(RectTransform rect, Rect screen)
        {
            var card = _metrics.Card;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2((screen.xMin - card.xMin) / _scale, (screen.yMin - card.yMin) / _scale);
            rect.sizeDelta = new Vector2(screen.width / _scale, screen.height / _scale);
        }

        void SetVisible(bool visible)
        {
            if (_blocker != null && _blocker.gameObject.activeSelf != visible)
                _blocker.gameObject.SetActive(visible);
            if (_card != null && _card.gameObject.activeSelf != visible)
                _card.gameObject.SetActive(visible);
        }

        void BuildIfNeeded()
        {
            if (_built)
                return;

            _built = true;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var root = (RectTransform)transform;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;

            // The blocker keeps taps off the map while the result is open; the bars stay usable.
            _blocker = Graphic("DeliveryResultBlocker", transform, Blocker, true);
            _card = Graphic("DeliveryResultCard", transform, Surface, true);
            var stroke = Graphic("Stroke", _card, MapHudPalette.Rule, false);
            stroke.anchorMin = new Vector2(0f, 1f);
            stroke.anchorMax = new Vector2(1f, 1f);
            stroke.pivot = new Vector2(0.5f, 1f);
            stroke.sizeDelta = new Vector2(0f, 2f);
            stroke.anchoredPosition = Vector2.zero;

            var iconItem = new GameObject("DeliveryResultIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            iconItem.hideFlags = HideFlags.DontSave;
            iconItem.transform.SetParent(_card, false);
            _icon = iconItem.GetComponent<Image>();
            _icon.sprite = UiIcons.Get(UiIcons.Check);
            _icon.color = MapHudPalette.Accent;
            _icon.preserveAspect = true;
            _icon.raycastTarget = false;

            _title = Label(_card, "DeliveryResultTitle", font, FontStyle.Bold, MapHudPalette.Text);
            _route = Label(_card, "DeliveryResultRoute", font, FontStyle.Normal, MapHudPalette.TextMuted);
            string[] names = { "Reward", "Duration", "Score" };
            for (var i = 0; i < MapContractResultLayout.TileCount; i++)
            {
                _tiles[i] = Graphic("DeliveryResult" + names[i], _card, MapHudPalette.Card, false);
                _tileLabels[i] = Label(_tiles[i], "Label", font, FontStyle.Normal, MapHudPalette.TextMuted);
                _tileValues[i] = Label(
                    _tiles[i],
                    "Value",
                    font,
                    FontStyle.Bold,
                    i == MapContractResultLayout.RewardTile ? MapHudPalette.Accent : MapHudPalette.Text);
            }

            var continueItem = new GameObject(
                "DeliveryResultContinue",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(Button));
            continueItem.hideFlags = HideFlags.DontSave;
            continueItem.transform.SetParent(_card, false);
            var continueImage = continueItem.GetComponent<Image>();
            continueImage.color = MapHudPalette.ButtonActive;
            continueImage.raycastTarget = true;
            _continue = continueItem.GetComponent<Button>();
            _continue.targetGraphic = continueImage;
            _continue.onClick.AddListener(Continue);
            _continueLabel = Label(continueItem.transform, "Label", font, FontStyle.Bold, MapHudPalette.Text);
            _continueLabel.alignment = TextAnchor.MiddleCenter;
            var labelRect = _continueLabel.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(8f, 0f);
            labelRect.offsetMax = new Vector2(-8f, 0f);
            SetVisible(false);
        }

        static void Clip(Text label)
        {
            if (label != null && label.rectTransform.rect.width > 8f)
                MapManagementLayout.ClipLabel(label);
        }

        static string TextOf(Text label)
        {
            return label != null && label.gameObject.activeInHierarchy ? label.text ?? "" : "";
        }

        static string City(string cityId, string unknownKey)
        {
            if (!string.IsNullOrEmpty(cityId) && MapCities.TryGet(cityId, out _))
                return Line(MapContent.Table, MapContent.CityKey(cityId));
            return Line(OpsContent.Table, unknownKey);
        }

        static string Line(string tableName, string key)
        {
            var database = LocalizationSettings.StringDatabase;
            var locale = LocalizationSettings.SelectedLocale;
            if (database == null || locale == null)
                return key;

            var table = database.GetTable(tableName, locale) as UnityEngine.Localization.Tables.StringTable;
            var entry = table != null ? table.GetEntry(key) : null;
            var text = entry != null ? entry.GetLocalizedString() : "";
            return string.IsNullOrWhiteSpace(text) ? key : text;
        }

        static RectTransform Graphic(string name, Transform parent, Color color, bool raycast)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var image = item.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return (RectTransform)item.transform;
        }

        static Text Label(Transform parent, string name, Font font, FontStyle style, Color color)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var text = item.GetComponent<Text>();
            text.font = font;
            text.fontStyle = style;
            text.color = color;
            text.raycastTarget = false;
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.alignment = TextAnchor.MiddleLeft;
            return text;
        }
    }
}
