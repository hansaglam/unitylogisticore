using System;
using System.Collections.Generic;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>One offer row of the city panel: the contract and the copy the row shows.</summary>
    public readonly struct MapCityOffer
    {
        public MapCityOffer(string contractId, string destinationCityId, string reward, string currency, int scale, bool cold, int optionCount)
        {
            ContractId = contractId ?? "";
            DestinationCityId = destinationCityId ?? "";
            Reward = reward ?? "";
            Currency = currency ?? "";
            Scale = scale;
            Cold = cold;
            OptionCount = optionCount;
        }

        public string ContractId { get; }
        public string DestinationCityId { get; }
        public string Reward { get; }
        public string Currency { get; }
        public int Scale { get; }
        public bool Cold { get; }
        public int OptionCount { get; }
    }

    /// <summary>What the city panel knows about the player's warehouse in the city.</summary>
    public enum MapCityWarehouse
    {
        Unknown = 0,
        None = 1,
        Owned = 2
    }

    /// <summary>
    /// Pure reads of the city panel (İ4): the player's warehouse in a city from the warehouse store, and the open
    /// offers whose origin is the city from the contracts snapshot. Nothing is computed; no bonus is derived.
    /// </summary>
    public static class MapCityPanelModel
    {
        public static MapCityWarehouse Warehouse(MapWarehouseSnapshot snapshot, string cityId)
        {
            if (snapshot.Status != MapWarehouseStatus.Ready && snapshot.Status != MapWarehouseStatus.Empty)
                return MapCityWarehouse.Unknown;
            for (var i = 0; i < snapshot.Items.Length; i++)
            {
                if (snapshot.Items[i].Owned && MapCities.Same(snapshot.Items[i].CityId, cityId))
                    return MapCityWarehouse.Owned;
            }

            return MapCityWarehouse.None;
        }

        /// <summary>Open offers leaving <paramref name="cityId"/> (old and new city ids match), in snapshot order.</summary>
        public static List<MapCityOffer> Offers(MapJobsSnapshot snapshot, string cityId)
        {
            var offers = new List<MapCityOffer>();
            if (snapshot.Status != MapJobsStatus.Ready || string.IsNullOrEmpty(cityId))
                return offers;
            for (var i = 0; i < snapshot.Items.Length; i++)
            {
                var item = snapshot.Items[i];
                if (!item.InCategory(MapJobCategory.Available) || !MapCities.Same(item.OriginCityId, cityId))
                    continue;
                offers.Add(new MapCityOffer(
                    item.ContractId, item.DestinationCityId, item.Reward, item.Currency, item.Scale, item.ColdChain, item.RouteOptions.Length));
            }

            return offers;
        }
    }


    /// <summary>
    /// The city panel's body under the city name in the right context panel (İ4, reworked after the owner's test):
    /// an image area on top for the city's picture (a neutral Material Symbols placeholder until the İ5 drawings;
    /// <see cref="SetCityImage"/> puts a drawing in the same slot), plate and region on one line, one short line of
    /// the player's warehouse status, and the open jobs leaving the city as a list of cards. A card opens the job
    /// card on the right. No coordinates are shown. While there is no backend session it offers the route demo,
    /// like the Contracts panel. Text never breaks inside a word (<see cref="MapTextFit"/>).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapCityPanel : MonoBehaviour
    {
        public const int MaxOfferRows = 4;

        /// <summary>The image area's height as a share of the panel width, held between these font multiples.</summary>
        public const float ImageAspect = 0.42f;
        public const float ImageMinFonts = 3.6f;
        public const float ImageMaxFonts = 6.5f;

        static readonly Color Row = new Color(0.045f, 0.086f, 0.125f, 0.22f);
        static readonly Color Card = new Color(0.060f, 0.110f, 0.160f, 0.55f);
        static readonly Color Frame = new Color(0.045f, 0.086f, 0.125f, 0.38f);
        static readonly Color Ink = MapHudPalette.Text;
        static readonly Color InkMuted = MapHudPalette.TextMuted;

        readonly Button[] _rows = new Button[MaxOfferRows];
        readonly Image[] _rowIcon = new Image[MaxOfferRows];
        readonly Text[] _rowTitle = new Text[MaxOfferRows];
        readonly Text[] _rowMeta = new Text[MaxOfferRows];
        readonly string[] _rowIds = new string[MaxOfferRows];
        readonly string[] _rowTitleFull = new string[MaxOfferRows];
        readonly string[] _rowMetaFull = new string[MaxOfferRows];
        Image _frame;
        Image _icon;
        Sprite _placeholder;
        bool _drawing;
        Text _plate;
        Image _warehouseIcon;
        Text _warehouse;
        Text _offersTitle;
        Text _empty;
        Text _more;
        Button _demo;
        Text _demoLabel;
        Text _demoMark;
        RectTransform _viewport;
        RectTransform _content;
        ScrollRect _scroll;
        string _plateFull = "";
        string _warehouseFull = "";
        string _offersTitleFull = "";
        string _emptyFull = "";
        string _moreFull = "";
        string _demoLabelFull = "";
        string _demoMarkFull = "";
        string _cityId = "";
        int _rowCount;
        Action<string> _openOffer;

        public string CityId => _cityId;
        /// <summary>The image area is shown with a sprite in it (the placeholder or an İ5 drawing).</summary>
        public bool IconVisible => _icon != null && _icon.gameObject.activeSelf && _icon.sprite != null
            && _frame != null && _frame.gameObject.activeSelf;
        /// <summary>The image area still holds the neutral placeholder (no İ5 drawing set).</summary>
        public bool ImageIsPlaceholder => !_drawing;
        public string PlateText => Shown(_plate);
        public string WarehouseText => Shown(_warehouse);
        public string OffersTitle => Shown(_offersTitle);
        public string EmptyText => Shown(_empty);
        public string MoreText => Shown(_more);
        public int OfferRowCount => _rowCount;
        public bool DemoVisible => _demo != null && _demo.gameObject.activeSelf;
        public bool DemoMarkVisible => _demoMark != null && _demoMark.gameObject.activeSelf;
        public string OfferId(int index) => index >= 0 && index < _rowCount ? _rowIds[index] : "";
        public string OfferTitle(int index) => index >= 0 && index < _rowCount ? _rowTitle[index].text : "";
        public string OfferMeta(int index) => index >= 0 && index < _rowCount ? _rowMeta[index].text : "";
        internal RectTransform OfferRect(int index) => index >= 0 && index < MaxOfferRows && _rows[index] != null ? (RectTransform)_rows[index].transform : null;
        internal RectTransform Viewport => _viewport;
        internal RectTransform ImageRect => _frame != null ? _frame.rectTransform : null;
        internal Text PlateLabel => _plate;
        internal Text WarehouseLabel => _warehouse;
        internal Text OffersTitleLabel => _offersTitle;
        internal Text EmptyLabel => _empty;
        internal Text OfferTitleLabel(int index) => index >= 0 && index < MaxOfferRows ? _rowTitle[index] : null;
        internal Text OfferMetaLabel(int index) => index >= 0 && index < MaxOfferRows ? _rowMeta[index] : null;

        public static MapCityPanel Create(RectTransform parent, Font font, Action<string> openOffer)
        {
            var item = new GameObject("CityPanel", typeof(RectTransform));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var panel = item.AddComponent<MapCityPanel>();
            panel._openOffer = openOffer;
            panel.Build(font);
            item.SetActive(false);
            return panel;
        }

        void OnEnable()
        {
            MapJobsContractsRead.Applied -= Repaint;
            MapJobsContractsRead.Applied += Repaint;
            MapFacilityWarehouseRead.Applied -= Repaint;
            MapFacilityWarehouseRead.Applied += Repaint;
            MapDispatchDemo.Changed -= Repaint;
            MapDispatchDemo.Changed += Repaint;
        }

        void OnDisable()
        {
            MapJobsContractsRead.Applied -= Repaint;
            MapFacilityWarehouseRead.Applied -= Repaint;
            MapDispatchDemo.Changed -= Repaint;
        }

        void Repaint()
        {
            if (this == null || !isActiveAndEnabled || string.IsNullOrEmpty(_cityId))
                return;
            Present(_cityId);
        }

        public void Hide()
        {
            _cityId = "";
            if (gameObject.activeSelf)
                gameObject.SetActive(false);
        }

        /// <summary>
        /// Puts <paramref name="drawing"/> (an İ5 city drawing) in the image area, or the neutral placeholder back
        /// when it is null. Presentation only.
        /// </summary>
        public void SetCityImage(Sprite drawing)
        {
            _drawing = drawing != null;
            _icon.sprite = _drawing ? drawing : _placeholder;
            _icon.color = _drawing ? Color.white : MapHudPalette.Accent;
        }

        /// <summary>
        /// Shows <paramref name="cityId"/>. Returns true when the panel opened for a new city (the caller plays the
        /// one panel-open cue then, never on a repaint).
        /// </summary>
        public bool Present(string cityId)
        {
            if (!MapCities.TryGet(cityId, out var city))
            {
                Hide();
                return false;
            }

            var opened = !gameObject.activeSelf || _cityId != cityId;
            if (!gameObject.activeSelf)
                gameObject.SetActive(true);
            _cityId = cityId;
            var culture = LocaleService.CurrentCulture;
            var plate = MapDispatchCopy.Format(Line(OpsContent.CityPlate), city.Plate, culture);
            var region = Line(MapDispatchCopy.RegionKey(city.Region));
            _plateFull = MapDispatchCopy.Join(plate, region);
            switch (MapCityPanelModel.Warehouse(MapWarehouseStore.Current, cityId))
            {
                case MapCityWarehouse.Owned:
                    _warehouseFull = Line(OpsContent.CityWarehouseYes);
                    _warehouse.color = MapHudPalette.Accent;
                    break;
                case MapCityWarehouse.None:
                    _warehouseFull = Line(OpsContent.CityWarehouseNo);
                    _warehouse.color = Ink;
                    break;
                default:
                    _warehouseFull = Line(OpsContent.CityWarehouseUnknown);
                    _warehouse.color = InkMuted;
                    break;
            }

            _offersTitleFull = Line(OpsContent.CityOffers);
            var jobs = MapDispatch.Jobs;
            var offers = MapCityPanelModel.Offers(jobs, cityId);
            _rowCount = Mathf.Min(offers.Count, MaxOfferRows);
            for (var i = 0; i < MaxOfferRows; i++)
            {
                var show = i < _rowCount;
                _rows[i].gameObject.SetActive(show);
                _rowIds[i] = show ? offers[i].ContractId : "";
                if (!show)
                {
                    _rowTitleFull[i] = "";
                    _rowMetaFull[i] = "";
                    continue;
                }

                var offer = offers[i];
                _rowTitleFull[i] = "→ " + CityName(offer.DestinationCityId);
                var meta = MapDispatchCopy.Money(offer.Reward, offer.Currency, offer.Scale, culture);
                if (offer.Cold)
                    meta = MapDispatchCopy.Join(meta, Line(OpsContent.ColdChain));
                if (offer.OptionCount > 1)
                    meta = MapDispatchCopy.Join(meta, MapDispatchCopy.Format(Line(OpsContent.CityOfferRoutes), offer.OptionCount.ToString(culture), culture));
                else if (offer.OptionCount == 1)
                    meta = MapDispatchCopy.Join(meta, Line(OpsContent.RouteOnly));
                _rowMetaFull[i] = meta;
            }

            var ready = jobs.Status == MapJobsStatus.Ready || jobs.Status == MapJobsStatus.Empty;
            _emptyFull = !ready ? Line(OpsContent.CityOffersUnavailable) : offers.Count == 0 ? Line(OpsContent.CityOffersEmpty) : "";
            _moreFull = offers.Count > MaxOfferRows
                ? MapDispatchCopy.Format(Line(OpsContent.CityOffersMore), (offers.Count - MaxOfferRows).ToString(culture), culture)
                : "";
            var demoOffered = MapDispatchDemo.Active || MapJobsStore.Current.Status == MapJobsStatus.Unconfigured;
            _demo.gameObject.SetActive(demoOffered && !MapDispatchDemo.Active);
            _demoLabelFull = Line(OpsContent.RouteDemoOpen);
            _demoMarkFull = MapDispatchDemo.Active ? Line(OpsContent.RouteDemo) : "";
            ApplyFullText();
            return opened;
        }

        /// <summary>The unfitted copy back on the labels (Layout fits it to the current width).</summary>
        void ApplyFullText()
        {
            _plate.text = _plateFull;
            _warehouse.text = _warehouseFull;
            _offersTitle.text = _offersTitleFull;
            _empty.text = _emptyFull;
            _more.text = _moreFull;
            _demoLabel.text = _demoLabelFull;
            _demoMark.text = _demoMarkFull;
            for (var i = 0; i < MaxOfferRows; i++)
            {
                _rowTitle[i].text = _rowTitleFull[i] ?? "";
                _rowMeta[i].text = _rowMetaFull[i] ?? "";
            }
        }

        public bool TapOffer(int index)
        {
            if (index < 0 || index >= _rowCount || string.IsNullOrEmpty(_rowIds[index]))
                return false;
            _openOffer?.Invoke(_rowIds[index]);
            return true;
        }

        public bool TapDemo()
        {
            if (!DemoVisible)
                return false;
            MapDispatchDemo.Begin();
            Present(_cityId);
            return true;
        }

        /// <summary>
        /// Fills the area below <paramref name="top"/> of the context panel; scrolls when the content is taller.
        /// Font sizes are the context panel's; cards and buttons are at least one touch target high.
        /// </summary>
        public void Layout(float top, float left, float right, int font, int title, float touch)
        {
            var rect = (RectTransform)transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, 8f);
            rect.offsetMax = new Vector2(-right, -top);
            if (!gameObject.activeSelf)
                return;
            ApplyFullText();
            var small = Mathf.Max(11, font - 1);
            var min = Mathf.Max(11, font - 3);
            var width = Mathf.Max(1f, _content.rect.width);

            // Image area: full width, height from the width and held between font multiples.
            var imageH = Mathf.Clamp(width * ImageAspect, font * ImageMinFonts, font * ImageMaxFonts);
            var frame = _frame.rectTransform;
            frame.anchorMin = new Vector2(0f, 1f);
            frame.anchorMax = new Vector2(1f, 1f);
            frame.pivot = new Vector2(0.5f, 1f);
            frame.anchoredPosition = Vector2.zero;
            frame.sizeDelta = new Vector2(0f, imageH);
            var iconRect = _icon.rectTransform;
            iconRect.anchorMin = Vector2.zero;
            iconRect.anchorMax = Vector2.one;
            var inset = _drawing ? 4f : imageH * 0.22f;
            iconRect.offsetMin = new Vector2(inset, inset);
            iconRect.offsetMax = new Vector2(-inset, -inset);
            var y = imageH;

            y = LineAt(_plate, _plateFull, font, min, FontStyle.Bold, Ink, y + 8f, 0f);
            var warehouseTop = y + 4f;
            var iconSize = font * 1.15f;
            PlaceIcon(_warehouseIcon, 0f, warehouseTop + Mathf.Max(0f, (font * 1.3f - iconSize) * 0.5f), iconSize);
            y = LineAt(_warehouse, _warehouseFull, small, min, FontStyle.Normal, _warehouse.color, warehouseTop, iconSize + 6f);
            y = WordsAt(_demoMark, _demoMarkFull, small, min, FontStyle.Bold, MapHudPalette.Accent, y + 6f);
            y = LineAt(_offersTitle, _offersTitleFull, font, min, FontStyle.Bold, MapHudPalette.Accent, y + 12f, 0f);
            for (var i = 0; i < MaxOfferRows; i++)
            {
                if (!_rows[i].gameObject.activeSelf)
                    continue;
                const float pad = 8f;
                var titleH = font * 1.3f;
                var metaH = small * 1.3f;
                var rowH = Mathf.Max(touch, pad + titleH + metaH + pad);
                var row = (RectTransform)_rows[i].transform;
                row.anchorMin = new Vector2(0f, 1f);
                row.anchorMax = new Vector2(1f, 1f);
                row.pivot = new Vector2(0f, 1f);
                row.anchoredPosition = new Vector2(0f, -(y + 6f));
                row.sizeDelta = new Vector2(0f, rowH);
                var cardIcon = Mathf.Min(rowH - pad * 2f, font * 1.6f);
                PlaceIcon(_rowIcon[i], pad, (rowH - cardIcon) * 0.5f, cardIcon);
                var textLeft = pad + cardIcon + 8f;
                var textTop = (rowH - titleH - metaH) * 0.5f;
                Place(_rowTitle[i].rectTransform, textLeft, textTop, titleH, pad);
                Style(_rowTitle[i], font, FontStyle.Bold, Ink);
                MapTextFit.Line(_rowTitle[i], _rowTitleFull[i], font, min);
                Place(_rowMeta[i].rectTransform, textLeft, textTop + titleH, metaH, pad);
                Style(_rowMeta[i], small, FontStyle.Normal, InkMuted);
                MapTextFit.Line(_rowMeta[i], _rowMetaFull[i], small, min);
                y += 6f + rowH;
            }

            y = WordsAt(_empty, _emptyFull, font, min, FontStyle.Normal, InkMuted, y + 6f);
            y = LineAt(_more, _moreFull, small, min, FontStyle.Normal, InkMuted, y + 4f, 0f);
            if (_demo.gameObject.activeSelf)
            {
                var demo = (RectTransform)_demo.transform;
                demo.anchorMin = new Vector2(0f, 1f);
                demo.anchorMax = new Vector2(1f, 1f);
                demo.pivot = new Vector2(0f, 1f);
                demo.anchoredPosition = new Vector2(0f, -(y + 8f));
                demo.sizeDelta = new Vector2(0f, touch);
                Style(_demoLabel, font, FontStyle.Bold, Ink);
                _demoLabel.alignment = TextAnchor.MiddleCenter;
                MapTextFit.Line(_demoLabel, _demoLabelFull, font, min);
                y += 8f + touch;
            }

            _content.sizeDelta = new Vector2(0f, y + 4f);
            var scrolls = y + 4f > _viewport.rect.height + 1f;
            _scroll.vertical = scrolls;
            if (!scrolls)
                _content.anchoredPosition = Vector2.zero;
        }

        /// <summary>One line (no wrap) at <paramref name="y"/>: steps down to <paramref name="min"/>, then "…".</summary>
        float LineAt(Text label, string text, int size, int min, FontStyle style, Color color, float y, float leftInset)
        {
            var show = !string.IsNullOrEmpty(text);
            label.gameObject.SetActive(show);
            if (!show)
                return y;
            Style(label, size, style, color);
            var height = size * 1.3f;
            Place(label.rectTransform, leftInset, y, height, 0f);
            MapTextFit.Line(label, text, size, min);
            return y + height;
        }

        /// <summary>Wrapped text at <paramref name="y"/> that never breaks inside a word (at most four lines).</summary>
        float WordsAt(Text label, string text, int size, int min, FontStyle style, Color color, float y)
        {
            var show = !string.IsNullOrEmpty(text);
            label.gameObject.SetActive(show);
            if (!show)
                return y;
            Style(label, size, style, color);
            Place(label.rectTransform, 0f, y, size * 1.3f, 0f);
            var preferred = MapTextFit.Words(label, text, size, min);
            var height = Mathf.Max(label.fontSize * 1.3f, Mathf.Min(preferred + 2f, label.fontSize * 1.25f * 4f));
            Place(label.rectTransform, 0f, y, height, 0f);
            return y + height;
        }

        static void Style(Text label, int size, FontStyle style, Color color)
        {
            label.fontSize = size;
            label.fontStyle = style;
            label.color = color;
            label.alignment = TextAnchor.UpperLeft;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
        }

        static void Place(RectTransform rect, float left, float y, float height, float right)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(left, -y);
            rect.sizeDelta = new Vector2(-(left + right), height);
        }

        static void PlaceIcon(Image icon, float x, float y, float size)
        {
            var rect = icon.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = new Vector2(x, -y);
        }

        void Build(Font font)
        {
            var root = (RectTransform)transform;
            _viewport = Host("CityViewport", root);
            _viewport.anchorMin = Vector2.zero;
            _viewport.anchorMax = Vector2.one;
            _viewport.offsetMin = Vector2.zero;
            _viewport.offsetMax = Vector2.zero;
            var mask = _viewport.gameObject.AddComponent<Image>();
            mask.color = new Color(1f, 1f, 1f, 0f);
            mask.raycastTarget = true;
            _viewport.gameObject.AddComponent<RectMask2D>();
            _content = Host("CityContent", _viewport);
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.sizeDelta = Vector2.zero;
            _scroll = root.gameObject.AddComponent<ScrollRect>();
            _scroll.viewport = _viewport;
            _scroll.content = _content;
            _scroll.horizontal = false;
            _scroll.vertical = false;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            var frame = new GameObject("CityImage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            frame.hideFlags = HideFlags.DontSave;
            frame.transform.SetParent(_content, false);
            _frame = frame.GetComponent<Image>();
            _frame.color = Frame;
            _frame.raycastTarget = false;
            _placeholder = UiIcons.Get(UiIcons.City);
            _icon = Icon(frame.transform, "CityIcon", UiIcons.City, MapHudPalette.Accent);
            _plate = Label(_content, "Plate", font);
            _warehouseIcon = Icon(_content, "WarehouseIcon", UiIcons.Warehouse, Ink);
            _warehouse = Label(_content, "Warehouse", font);
            _demoMark = Label(_content, "DemoMark", font);
            _offersTitle = Label(_content, "OffersTitle", font);
            for (var i = 0; i < MaxOfferRows; i++)
            {
                var slot = i;
                var row = new GameObject("CityOffer" + i, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                row.hideFlags = HideFlags.DontSave;
                row.transform.SetParent(_content, false);
                var image = row.GetComponent<Image>();
                image.color = Card;
                _rows[i] = row.GetComponent<Button>();
                _rows[i].targetGraphic = image;
                _rows[i].onClick.AddListener(() => TapOffer(slot));
                _rowIcon[i] = Icon(row.transform, "Icon", UiIcons.Truck, MapHudPalette.Accent);
                _rowTitle[i] = Label(row.transform, "Title", font);
                _rowMeta[i] = Label(row.transform, "Meta", font);
                _rowIds[i] = "";
                _rowTitleFull[i] = "";
                _rowMetaFull[i] = "";
                row.SetActive(false);
            }

            _empty = Label(_content, "Empty", font);
            _more = Label(_content, "More", font);
            var demo = new GameObject("CityRouteDemo", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            demo.hideFlags = HideFlags.DontSave;
            demo.transform.SetParent(_content, false);
            var demoImage = demo.GetComponent<Image>();
            demoImage.color = Row;
            _demo = demo.GetComponent<Button>();
            _demo.targetGraphic = demoImage;
            _demo.onClick.AddListener(() => TapDemo());
            _demoLabel = Label(demo.transform, "Label", font);
            var label = _demoLabel.rectTransform;
            label.anchorMin = Vector2.zero;
            label.anchorMax = Vector2.one;
            label.offsetMin = new Vector2(6f, 0f);
            label.offsetMax = new Vector2(-6f, 0f);
            demo.SetActive(false);
        }

        void OnDestroy()
        {
            for (var i = 0; i < MaxOfferRows; i++)
            {
                if (_rows[i] != null)
                    _rows[i].onClick.RemoveAllListeners();
            }

            if (_demo != null)
                _demo.onClick.RemoveAllListeners();
        }

        static RectTransform Host(string name, Transform parent)
        {
            var item = new GameObject(name, typeof(RectTransform));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            return (RectTransform)item.transform;
        }

        static Image Icon(Transform parent, string name, string icon, Color color)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var image = item.GetComponent<Image>();
            image.sprite = UiIcons.Get(icon);
            image.color = color;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        static Text Label(Transform parent, string name, Font font)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var text = item.GetComponent<Text>();
            text.font = font;
            text.color = Ink;
            text.raycastTarget = false;
            text.supportRichText = false;
            return text;
        }

        static string CityName(string cityId)
        {
            if (!MapCities.TryGet(cityId, out var city))
                return Line(OpsContent.JobsDestinationUnknown);
            return MapCities.Name(city, LocaleService.CurrentCode);
        }

        static string Shown(Text label)
        {
            return label != null && label.gameObject.activeSelf ? label.text : "";
        }

        static string Line(string key)
        {
            return string.IsNullOrEmpty(key) ? "" : MapDispatchCard.Resolve(key) ?? "";
        }
    }
}
