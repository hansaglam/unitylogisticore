using LogistiCore.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// Fleet list/detail inside MapManagementPanel. No purchases, no fake runtime vehicles.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapFleetView : MonoBehaviour
    {
        public const int MaxRows = 20;
        static readonly Color Row = new Color(0.045f, 0.086f, 0.125f, 0.35f);
        static readonly Color RowSelected = new Color(0.070f, 0.155f, 0.190f, 0.45f);

        RectTransform _status;
        Text _statusText;
        RectTransform _list;
        ScrollRect _scroll;
        RectTransform _content;
        RectTransform _detail;
        RectTransform _detailScroll;
        ScrollRect _detailScrollRect;
        RectTransform _detailContent;
        Text _detailName;
        Text _detailBody;
        Button _focus;
        Text _focusLabel;
        Button _back;
        Text _backLabel;
        readonly Button[] _rows = new Button[MaxRows];
        readonly Text[] _rowTitle = new Text[MaxRows];
        readonly Text[] _rowMeta = new Text[MaxRows];
        readonly string[] _rowIds = new string[MaxRows];
        bool _built;
        bool _placed;
        bool _detailPage;
        bool _expanded;
        float _pad;
        float _top;
        float _font;
        float _title;
        float _touch;
        float _scale = 1f;
        MapFleetSnapshot _shown;
        string _detailLaidOutId = "";
        bool _split;
        float _listFraction = MapJobsLayout.ListShare;

        public MapFleetStatus Status => MapFleetStore.Current.Status;
        public string SelectedId => MapFleetStore.Current.SelectedId;
        public string StatusText => _statusText != null ? _statusText.text : string.Empty;
        public string DetailName => _detailName != null && _detail.gameObject.activeSelf ? _detailName.text : string.Empty;
        public string DetailBody => _detailBody != null && _detail.gameObject.activeSelf ? _detailBody.text : string.Empty;
        public bool FocusActive => _focus != null && _focus.gameObject.activeInHierarchy && _focus.interactable;
        public bool DetailVisible => _detail != null && _detail.gameObject.activeInHierarchy;
        public bool ListVisible => _list != null && _list.gameObject.activeSelf;

        public string RowId(int index)
        {
            if (index < 0 || index >= _rowIds.Length)
                return "";
            return _rowIds[index] ?? "";
        }

        public string RowTitle(int index)
        {
            if (index < 0 || index >= _rowTitle.Length || _rowTitle[index] == null || !_rows[index].gameObject.activeSelf)
                return "";
            return _rowTitle[index].text ?? "";
        }

        public string RowMetaText(int index)
        {
            if (index < 0 || index >= _rowMeta.Length || _rowMeta[index] == null || !_rows[index].gameObject.activeSelf)
                return "";
            return _rowMeta[index].text ?? "";
        }
        public int ActiveRowCount
        {
            get
            {
                var count = 0;
                for (var i = 0; i < _rows.Length; i++)
                {
                    if (_rows[i] != null && _rows[i].gameObject.activeSelf)
                        count++;
                }

                return count;
            }
        }

        /// <summary>The expanded panel is wide enough for the list and the detail side by side.</summary>
        internal bool SplitActive => _split;

        /// <summary>The list and the detail are both shown, the list on the left of the detail.</summary>
        internal bool ListBesideDetail =>
            ListVisible && DetailVisible && _list.anchorMax.x < 1f && _list.anchorMax.x <= _detail.anchorMin.x + 0.0001f;

        internal float ListFractionShown => _listFraction;
        internal bool BackVisible => _back != null && _back.gameObject.activeInHierarchy;
        internal bool DetailScrollEnabled => _detailScrollRect != null && _detailScrollRect.vertical;

        internal Rect BackHitPixels()
        {
            return _back == null ? default : MapManagementLayout.HitRect((RectTransform)_back.transform, PlacedScale());
        }

        /// <summary>True when the scrolling detail text reaches under the focus button.</summary>
        internal bool DetailTextUnderFocus()
        {
            if (!DetailVisible || _focus == null || !_focus.gameObject.activeInHierarchy)
                return false;
            var text = WorldRect(_detailScroll);
            var focus = WorldRect((RectTransform)_focus.transform);
            var x = Mathf.Min(text.xMax, focus.xMax) - Mathf.Max(text.xMin, focus.xMin);
            var y = Mathf.Min(text.yMax, focus.yMax) - Mathf.Max(text.yMin, focus.yMin);
            return x > 0.5f && y > 0.5f;
        }

        /// <summary>True when a row's kind and its state line overlap.</summary>
        internal bool RowTitleOverlapsMeta(int index)
        {
            if (index < 0 || index >= _rows.Length || _rows[index] == null || !_rows[index].gameObject.activeSelf)
                return false;
            var title = WorldRect(_rowTitle[index].rectTransform);
            var meta = WorldRect(_rowMeta[index].rectTransform);
            return Mathf.Min(title.yMax, meta.yMax) - Mathf.Max(title.yMin, meta.yMin) > 0.5f;
        }

        public static MapFleetView Attach(RectTransform panel)
        {
            if (panel == null)
                return null;

            var existing = panel.GetComponentInChildren<MapFleetView>(true);
            if (existing != null)
                return existing;

            var item = new GameObject("ManagementFleet", typeof(RectTransform));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(panel, false);
            var view = item.AddComponent<MapFleetView>();
            view.BuildIfNeeded();
            return view;
        }

        void Awake()
        {
            BuildIfNeeded();
        }

        void OnEnable()
        {
            MapFleetStateRead.Applied -= OnFleetApplied;
            MapFleetStateRead.Applied += OnFleetApplied;
            MapFleetStateRead.TryRefresh();
            Refresh();
        }

        void OnDisable()
        {
            MapFleetStateRead.Applied -= OnFleetApplied;
        }

        void OnFleetApplied()
        {
            Refresh();
        }

        public void Refresh()
        {
            BuildIfNeeded();
            Present(MapFleetStore.Current);
            if (_placed)
                Layout();
        }

        public void Select(string assetId)
        {
            MapFleetStore.Select(assetId);
            if (!string.IsNullOrEmpty(assetId))
                _detailPage = true;
            Refresh();
        }

        public void ShowList()
        {
            _detailPage = false;
            Refresh();
        }

        public bool TryFocusSelected()
        {
            var snapshot = MapFleetStore.Current;
            if (!snapshot.TryGet(snapshot.SelectedId, out var asset))
                return false;

            var shell = GetComponentInParent<MapCommandShell>();
            var rig = shell != null ? FindRig(shell) : null;
            if (rig == null)
                return false;

            if (asset.HasGps)
            {
                rig.FocusWorldPoint(MapProjection.Project(asset.Latitude, asset.Longitude));
                return true;
            }

            if (asset.HasKnownCity && MapCities.TryGet(asset.LocationCityId, out var city))
            {
                if (shell != null)
                    shell.ShowCity(city.Id);
                rig.FocusWorldPoint(MapProjection.Project(city.Latitude, city.Longitude));
                return true;
            }

            return false;
        }

        public Rect RowHitPixels(int index)
        {
            if (index < 0 || index >= _rows.Length || _rows[index] == null)
                return default;

            var panel = GetComponentInParent<MapManagementPanel>();
            var scale = panel != null ? panel.PlacedCanvasScale : _scale;
            return MapManagementLayout.HitRect((RectTransform)_rows[index].transform, scale);
        }

        public Rect FocusHitPixels()
        {
            return MapManagementLayout.HitRect((RectTransform)_focus.transform, PlacedScale());
        }

        float PlacedScale()
        {
            var panel = GetComponentInParent<MapManagementPanel>();
            return panel != null ? panel.PlacedCanvasScale : _scale;
        }

        public void Place(float pad, float top, float font, float title, float touch, float scale, bool expanded)
        {
            BuildIfNeeded();
            _pad = pad;
            _top = top;
            _font = font;
            _title = title;
            _touch = touch;
            _scale = scale < 0.0001f ? 1f : scale;
            _expanded = expanded;
            _placed = true;
            Present(MapFleetStore.Current);
            Layout();
        }

        void Layout()
        {
            if (!_placed || _list == null || _status == null)
                return;

            var root = (RectTransform)transform;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = new Vector2(_pad, _pad);
            root.offsetMax = new Vector2(-_pad, -_top);

            var type = ReadType();
            var statusH = Mathf.Max(_touch * 0.55f, type.Label * 1.6f);
            _status.anchorMin = new Vector2(0f, 1f);
            _status.anchorMax = new Vector2(1f, 1f);
            _status.pivot = new Vector2(0.5f, 1f);
            _status.anchoredPosition = Vector2.zero;
            _status.sizeDelta = new Vector2(0f, statusH);
            _statusText.fontSize = type.Label;
            _statusText.alignment = TextAnchor.UpperLeft;

            // Decided in points like the Contracts panel, so a 932x430 phone and a 3x 2868x1320 phone
            // both get the list and the selected vehicle side by side.
            var canvasPerPoint = MapJobsLayout.CanvasPerPoint(_touch);
            var split = _expanded && MapJobsLayout.Split(root.rect.width, canvasPerPoint);
            var listFraction = MapJobsLayout.ListFraction(root.rect.width, canvasPerPoint);
            _split = split;
            _listFraction = listFraction;
            var stackedDetail = _expanded && _detailPage && !split;
            var ready = _shown.Status == MapFleetStatus.Ready && _shown.Assets != null && _shown.Assets.Length > 0;
            var showList = !stackedDetail && ready;
            var showDetail = ready
                && _expanded
                && !string.IsNullOrEmpty(_shown.SelectedId)
                && (split || stackedDetail);

            _list.gameObject.SetActive(showList);
            _detail.gameObject.SetActive(showDetail);
            _back.gameObject.SetActive(stackedDetail && showDetail);
            var top = statusH + 6f;
            if (showList)
            {
                _list.anchorMin = new Vector2(0f, 0f);
                _list.anchorMax = showDetail && split ? new Vector2(listFraction, 1f) : new Vector2(1f, 1f);
                _list.offsetMin = Vector2.zero;
                _list.offsetMax = new Vector2(showDetail && split ? -8f : 0f, -top);
            }

            _focusLabel.fontSize = type.Action;
            _backLabel.fontSize = type.Action;
            if (showDetail)
            {
                _detail.anchorMin = split ? new Vector2(listFraction, 0f) : new Vector2(0f, 0f);
                _detail.anchorMax = Vector2.one;
                _detail.offsetMin = new Vector2(split ? 10f : 0f, stackedDetail ? _touch + 8f : 0f);
                _detail.offsetMax = new Vector2(0f, -top);

                // The focus action sits along the bottom of the detail, one touch target high; the
                // text above it scrolls when it does not fit, so nothing runs under the button.
                var actions = 0f;
                if (_focus.gameObject.activeSelf)
                {
                    var focus = (RectTransform)_focus.transform;
                    focus.anchorMin = new Vector2(0f, 0f);
                    focus.anchorMax = new Vector2(1f, 0f);
                    focus.pivot = new Vector2(0.5f, 0f);
                    focus.sizeDelta = new Vector2(0f, _touch);
                    focus.anchoredPosition = Vector2.zero;
                    if (_focusLabel.rectTransform.rect.width > 8f)
                        MapManagementLayout.ClipLabel(_focusLabel);
                    actions = _touch + 8f;
                }

                _detailScroll.anchorMin = Vector2.zero;
                _detailScroll.anchorMax = Vector2.one;
                _detailScroll.offsetMin = new Vector2(0f, actions);
                _detailScroll.offsetMax = Vector2.zero;
                var contentHeight = LayoutDetail(type) + 8f;
                _detailContent.anchorMin = new Vector2(0f, 1f);
                _detailContent.anchorMax = new Vector2(1f, 1f);
                _detailContent.pivot = new Vector2(0.5f, 1f);
                _detailContent.sizeDelta = new Vector2(0f, contentHeight);
                var selectedId = _shown.SelectedId ?? "";
                if (selectedId != _detailLaidOutId)
                {
                    _detailLaidOutId = selectedId;
                    _detailContent.anchoredPosition = Vector2.zero;
                }

                var scrolls = contentHeight > _detailScroll.rect.height + 1f;
                _detailScrollRect.horizontal = false;
                _detailScrollRect.vertical = scrolls;
                if (!scrolls)
                    _detailContent.anchoredPosition = Vector2.zero;
            }
            else
            {
                _detailScrollRect.vertical = false;
                _detailLaidOutId = "";
            }

            if (stackedDetail && showDetail)
            {
                var back = (RectTransform)_back.transform;
                back.anchorMin = new Vector2(0f, 0f);
                back.anchorMax = new Vector2(0f, 0f);
                back.pivot = new Vector2(0f, 0f);
                back.sizeDelta = new Vector2(
                    Mathf.Min(
                        Mathf.Max(_touch * 2f, MapManagementLayout.ControlWidth(_backLabel.text, type.Action, _touch, 12f)),
                        Mathf.Max(_touch * 2f, root.rect.width * 0.48f)),
                    _touch);
                back.anchoredPosition = Vector2.zero;
            }

            var titleH = type.Value * 1.22f;
            var metaH = type.Label * 1.22f;
            var rowH = Mathf.Max(_touch, 8f + titleH + 4f + metaH + 8f);
            var used = 0;
            for (var i = 0; i < _rows.Length; i++)
            {
                if (_rows[i] == null || !_rows[i].gameObject.activeSelf)
                    continue;

                var row = (RectTransform)_rows[i].transform;
                row.anchorMin = new Vector2(0f, 1f);
                row.anchorMax = new Vector2(1f, 1f);
                row.pivot = new Vector2(0.5f, 1f);
                row.sizeDelta = new Vector2(0f, rowH);
                row.anchoredPosition = new Vector2(0f, -used * (rowH + 6f));
                // Title and state stacked from the top of the row, so larger type never overlaps.
                var inner = 8f + titleH + 4f + metaH + 8f;
                var y = Mathf.Max(0f, (rowH - inner) * 0.5f) + 8f;
                PlaceTop(_rowTitle[i].rectTransform, 10f, y, titleH);
                PlaceTop(_rowMeta[i].rectTransform, 10f, y + titleH + 4f, metaH);
                _rowTitle[i].fontSize = type.Value;
                _rowMeta[i].fontSize = type.Label;
                _rowTitle[i].alignment = TextAnchor.UpperLeft;
                _rowMeta[i].alignment = TextAnchor.UpperLeft;
                MapManagementLayout.ClipLabel(_rowTitle[i]);
                MapManagementLayout.ClipLabel(_rowMeta[i]);
                used++;
            }

            _content.sizeDelta = new Vector2(0f, used * (rowH + 6f));
            _scroll.vertical = showList && _content.sizeDelta.y > _list.rect.height + 1f;
        }

        /// <summary>Stacks the vehicle name and its facts in the scrolling detail; returns the height.</summary>
        float LayoutDetail(FleetType type)
        {
            var y = 8f;
            var nameH = type.Title * 1.3f;
            _detailName.fontSize = type.Title;
            PlaceTop(_detailName.rectTransform, 10f, y, nameH);
            if (_detailName.rectTransform.rect.width > 8f)
                MapManagementLayout.ClipLabel(_detailName);
            y += nameH + 8f;

            _detailBody.fontSize = type.Value;
            _detailBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            _detailBody.verticalOverflow = VerticalWrapMode.Truncate;
            PlaceTop(_detailBody.rectTransform, 10f, y, type.Value * 1.3f);
            var lines = 1;
            var body = _detailBody.text ?? "";
            for (var i = 0; i < body.Length; i++)
            {
                if (body[i] == '\n')
                    lines++;
            }

            var bodyH = Mathf.Max(_detailBody.preferredHeight, lines * type.Value * 1.3f) + 4f;
            PlaceTop(_detailBody.rectTransform, 10f, y, bodyH);
            return y + bodyH;
        }

        readonly struct FleetType
        {
            public readonly int Title;
            public readonly int Value;
            public readonly int Label;
            public readonly int Action;

            public FleetType(int title, int value, int label, int action)
            {
                Title = title;
                Value = value;
                Label = label;
                Action = action;
            }
        }

        /// <summary>
        /// Type sizes in canvas units. The old canvas clamps stay as a floor; on a phone, where the
        /// canvas scale is small, the point sizes win (names 17 pt, values 15 pt, labels 13 pt).
        /// </summary>
        FleetType ReadType()
        {
            var cpp = MapJobsLayout.CanvasPerPoint(_touch);
            var title = MapJobsLayout.Font(MapJobsLayout.RoutePoints, cpp, Mathf.Max(13, Mathf.RoundToInt(_title)));
            var value = MapJobsLayout.Font(MapJobsLayout.ValuePoints, cpp, Mathf.Max(12, Mathf.RoundToInt(_font)));
            var label = MapJobsLayout.Font(MapJobsLayout.LabelPoints, cpp, Mathf.Max(11, Mathf.RoundToInt(_font * 0.92f)));
            var action = MapJobsLayout.Font(MapJobsLayout.TabPoints, cpp, Mathf.Max(12, Mathf.RoundToInt(_font)));
            return new FleetType(title, value, label, action);
        }

        static void PlaceTop(RectTransform rect, float pad, float y, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(pad, -y);
            rect.sizeDelta = new Vector2(-pad * 2f, height);
        }

        static Rect WorldRect(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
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

            _statusText = Label(root, "ManagementFleetStatus", font, FontStyle.Normal, MapHudPalette.TextMuted);
            _status = _statusText.rectTransform;
            _statusText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _statusText.verticalOverflow = VerticalWrapMode.Truncate;

            _list = Host("ManagementFleetList", root);
            var viewport = Host("ManagementFleetViewport", _list);
            var image = viewport.gameObject.AddComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0f);
            image.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = Vector2.zero;
            _content = Host("ManagementFleetContent", viewport);
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.anchoredPosition = Vector2.zero;
            _scroll = _list.gameObject.AddComponent<ScrollRect>();
            _scroll.viewport = viewport;
            _scroll.content = _content;
            _scroll.horizontal = false;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 24f;
            for (var i = 0; i < MaxRows; i++)
            {
                var slot = i;
                _rows[i] = Action(_content, "ManagementFleetRow" + i, font, out _rowTitle[i]);
                _rowMeta[i] = Label(_rows[i].transform, "Meta", font, FontStyle.Normal, MapHudPalette.TextMuted);
                _rowTitle[i].alignment = TextAnchor.UpperLeft;
                _rowTitle[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                _rowMeta[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                _rowTitle[i].verticalOverflow = VerticalWrapMode.Truncate;
                _rowMeta[i].verticalOverflow = VerticalWrapMode.Truncate;
                _rowMeta[i].alignment = TextAnchor.MiddleLeft;
                Inset(_rowTitle[i].rectTransform, 10f, 24f, 6f, 8f);
                Inset(_rowMeta[i].rectTransform, 10f, 6f, 26f, 8f);
                _rows[i].onClick.AddListener(() => Select(_rowIds[slot]));
                _rows[i].gameObject.SetActive(false);
            }

            _detail = Host("ManagementFleetDetail", root);
            var detailImage = _detail.gameObject.AddComponent<Image>();
            detailImage.color = new Color(0.035f, 0.067f, 0.110f, 0.08f);
            detailImage.raycastTarget = true;
            // The detail text scrolls above the focus button on short landscape screens.
            _detailScroll = Host("ManagementFleetDetailScroll", _detail);
            Inset(_detailScroll, 0f, 0f, 0f, 0f);
            var detailViewport = Host("ManagementFleetDetailViewport", _detailScroll);
            var detailViewportImage = detailViewport.gameObject.AddComponent<Image>();
            detailViewportImage.color = new Color(1f, 1f, 1f, 0f);
            detailViewportImage.raycastTarget = true;
            detailViewport.gameObject.AddComponent<RectMask2D>();
            Inset(detailViewport, 0f, 0f, 0f, 0f);
            _detailContent = Host("ManagementFleetDetailContent", detailViewport);
            _detailContent.anchorMin = new Vector2(0f, 1f);
            _detailContent.anchorMax = new Vector2(1f, 1f);
            _detailContent.pivot = new Vector2(0.5f, 1f);
            _detailContent.sizeDelta = Vector2.zero;
            _detailContent.anchoredPosition = Vector2.zero;
            _detailScrollRect = _detailScroll.gameObject.AddComponent<ScrollRect>();
            _detailScrollRect.viewport = detailViewport;
            _detailScrollRect.content = _detailContent;
            _detailScrollRect.horizontal = false;
            _detailScrollRect.vertical = false;
            _detailScrollRect.movementType = ScrollRect.MovementType.Clamped;
            _detailScrollRect.scrollSensitivity = 24f;
            _detailName = Label(_detailContent, "ManagementFleetDetailName", font, FontStyle.Bold, MapHudPalette.Text);
            _detailBody = Label(_detailContent, "ManagementFleetDetailBody", font, FontStyle.Normal, MapHudPalette.TextMuted);
            _detailName.alignment = TextAnchor.UpperLeft;
            _detailBody.alignment = TextAnchor.UpperLeft;
            PlaceTop(_detailName.rectTransform, 10f, 8f, 32f);
            PlaceTop(_detailBody.rectTransform, 10f, 48f, 32f);
            _focus = Action(_detail, "ManagementFleetFocus", font, out _focusLabel);
            _focus.onClick.AddListener(() => TryFocusSelected());
            _back = Action(root, "ManagementFleetBack", font, out _backLabel);
            _back.onClick.AddListener(ShowList);
            _back.gameObject.SetActive(false);
            _detail.gameObject.SetActive(false);
        }

        void Present(MapFleetSnapshot snapshot)
        {
            _shown = snapshot;
            if (_statusText != null)
                _statusText.text = StatusCopy(snapshot);

            var assets = snapshot.Assets;
            var count = assets != null ? assets.Length : 0;
            var shown = 0;
            for (var i = 0; i < MaxRows; i++)
            {
                MapFleetAsset asset = default;
                var has = NextAsset(snapshot, ref shown, out asset);
                if (!has)
                {
                    _rows[i].gameObject.SetActive(false);
                    _rowIds[i] = "";
                    continue;
                }

                _rows[i].gameObject.SetActive(true);
                _rowIds[i] = asset.AssetId;
                _rowTitle[i].text = KindCopy(asset.Kind);
                _rowMeta[i].text = RowMeta(asset);
                var image = _rows[i].GetComponent<Image>();
                image.color = asset.AssetId == snapshot.SelectedId ? RowSelected : Row;
            }

            var ready = snapshot.Status == MapFleetStatus.Ready && count > 0;
            if (_list != null)
                _list.gameObject.SetActive(ready && !(_expanded && _detailPage));

            if (!ready)
            {
                if (_detail != null)
                    _detail.gameObject.SetActive(false);
                if (_back != null)
                    _back.gameObject.SetActive(false);
                return;
            }

            MapFleetAsset selected;
            var hasSelected = snapshot.TryGet(snapshot.SelectedId, out selected);
            if (!hasSelected)
            {
                if (_detail != null)
                    _detail.gameObject.SetActive(false);
                if (_focus != null)
                    _focus.gameObject.SetActive(false);
                return;
            }

            _detailName.text = KindCopy(selected.Kind);
            _detailBody.text = DetailCopy(selected);
            var canFocus = selected.HasGps || selected.HasKnownCity;
            _focus.gameObject.SetActive(canFocus);
            _focus.interactable = canFocus;
            if (canFocus)
                _focusLabel.text = selected.HasGps ? Line(OpsContent.FleetShowGps) : Line(OpsContent.FleetShowCity);
            _backLabel.text = Line(OpsContent.FleetBack);
        }

        static bool NextAsset(MapFleetSnapshot snapshot, ref int index, out MapFleetAsset asset)
        {
            var seen = 0;
            for (var i = 0; i < snapshot.Assets.Length; i++)
            {
                if (seen == index)
                {
                    index++;
                    asset = snapshot.Assets[i];
                    return true;
                }

                seen++;
            }

            asset = default;
            return false;
        }

        string StatusCopy(MapFleetSnapshot snapshot)
        {
            switch (snapshot.Status)
            {
                case MapFleetStatus.Loading:
                    return Line(OpsContent.FleetLoading);
                case MapFleetStatus.Error:
                    return Line(OpsContent.FleetError);
                case MapFleetStatus.Empty:
                    return Line(OpsContent.FleetEmpty);
                case MapFleetStatus.Ready:
                    return Line(OpsContent.FleetReady);
                default:
                    return Line(OpsContent.BodyFleet);
            }
        }

        string RowMeta(MapFleetAsset asset)
        {
            return StateCopy(asset);
        }

        string DetailCopy(MapFleetAsset asset)
        {
            var text = KindCopy(asset.Kind) + "\n" + StateCopy(asset);
            if (asset.HasAssignment)
                text += "\n" + Line(OpsContent.FleetAssigned);
            else
                text += "\n" + Line(OpsContent.FleetUnassigned);
            if (asset.HasCapacity)
                text += "\n" + Line(OpsContent.FleetCapacity) + " " + asset.Capacity;
            if (asset.HasGps)
                text += "\n" + Line(OpsContent.FleetLocationGps);
            else if (asset.HasKnownCity)
                text += "\n" + Line(OpsContent.FleetLocationCity);
            else
                text += "\n" + Line(OpsContent.FleetLocationUnknown);
            return text;
        }

        string KindCopy(MapFleetKind kind)
        {
            switch (kind)
            {
                case MapFleetKind.Truck:
                    return Line(OpsContent.FleetKindTruck);
                case MapFleetKind.Driver:
                    return Line(OpsContent.FleetKindDriver);
                case MapFleetKind.Trailer:
                    return Line(OpsContent.FleetKindTrailer);
                default:
                    return Line(OpsContent.FleetUnknown);
            }
        }

        string StateCopy(MapFleetAsset asset)
        {
            if (asset.Status == MapFleetAssetStatus.OutOfService)
                return Line(OpsContent.FleetOutOfService);
            if (asset.Available)
                return Line(OpsContent.FleetAvailable);
            if (asset.HasAssignment)
                return Line(OpsContent.FleetBusy);
            return Line(OpsContent.FleetUnknown);
        }

        static string Line(string key)
        {
            var database = LocalizationSettingsDatabase();
            if (database == null)
                return key;

            var locale = UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale;
            var table = locale != null
                ? database.GetTable(OpsContent.Table, locale) as UnityEngine.Localization.Tables.StringTable
                : null;
            var entry = table != null ? table.GetEntry(key) : null;
            var text = entry != null ? entry.GetLocalizedString() : "";
            return string.IsNullOrWhiteSpace(text) ? key : text;
        }

        static UnityEngine.Localization.Settings.LocalizedStringDatabase LocalizationSettingsDatabase()
        {
            return UnityEngine.Localization.Settings.LocalizationSettings.StringDatabase;
        }

        static MapCameraRig FindRig(MapCommandShell shell)
        {
            var scene = shell.gameObject.scene;
            if (!scene.IsValid())
                return null;
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var rig = roots[i].GetComponentInChildren<MapCameraRig>(true);
                if (rig != null)
                    return rig;
            }

            return null;
        }

        static RectTransform Host(string name, Transform parent)
        {
            var item = new GameObject(name, typeof(RectTransform));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            return (RectTransform)item.transform;
        }

        static Button Action(Transform parent, string name, Font font, out Text label)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var image = item.GetComponent<Image>();
            image.color = Row;
            image.raycastTarget = true;
            var button = item.GetComponent<Button>();
            button.targetGraphic = image;
            label = Label(item.transform, "Label", font, FontStyle.Bold, MapHudPalette.Text);
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            Inset(label.rectTransform, 8f, 0f, 0f, 8f);
            return button;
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
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.alignment = TextAnchor.MiddleLeft;
            return text;
        }

        static void Inset(RectTransform rect, float left, float bottom, float top, float right)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }
    }
}
