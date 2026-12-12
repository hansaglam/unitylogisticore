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
    /// The city panel's body under the city name in the right context panel (İ4): an icon slot (a neutral Material
    /// Symbols city icon until the İ5 drawings), plate and region, the player's warehouse here (with the existing
    /// warehouse bonus hint; the bonus itself is the backend's), and the open jobs leaving the city. A row opens the
    /// job card. While there is no backend session it offers the route demo, like the Contracts panel.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapCityPanel : MonoBehaviour
    {
        public const int MaxOfferRows = 4;

        static readonly Color Row = new Color(0.045f, 0.086f, 0.125f, 0.22f);
        static readonly Color Ink = MapHudPalette.Text;
        static readonly Color InkMuted = MapHudPalette.TextMuted;

        readonly Button[] _rows = new Button[MaxOfferRows];
        readonly Text[] _rowTitle = new Text[MaxOfferRows];
        readonly Text[] _rowMeta = new Text[MaxOfferRows];
        readonly string[] _rowIds = new string[MaxOfferRows];
        Image _icon;
        Text _plate;
        Image _warehouseIcon;
        Text _warehouse;
        Text _hint;
        Text _offersTitle;
        Text _empty;
        Text _more;
        Button _demo;
        Text _demoLabel;
        Text _demoMark;
        RectTransform _viewport;
        RectTransform _content;
        ScrollRect _scroll;
        string _cityId = "";
        int _rowCount;
        Action<string> _openOffer;

        public string CityId => _cityId;
        public bool IconVisible => _icon != null && _icon.gameObject.activeSelf && _icon.sprite != null;
        public string PlateText => Shown(_plate);
        public string WarehouseText => Shown(_warehouse);
        public string HintText => Shown(_hint);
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
            _plate.text = MapDispatchCopy.Join(plate, region);
            switch (MapCityPanelModel.Warehouse(MapWarehouseStore.Current, cityId))
            {
                case MapCityWarehouse.Owned:
                    _warehouse.text = Line(OpsContent.CityWarehouseYes);
                    _warehouse.color = MapHudPalette.Accent;
                    break;
                case MapCityWarehouse.None:
                    _warehouse.text = Line(OpsContent.CityWarehouseNo);
                    _warehouse.color = Ink;
                    break;
                default:
                    _warehouse.text = Line(OpsContent.CityWarehouseUnknown);
                    _warehouse.color = InkMuted;
                    break;
            }

            _hint.text = Line(OpsContent.CityWarehouseHint);
            _offersTitle.text = Line(OpsContent.CityOffers);
            var jobs = MapDispatch.Jobs;
            var offers = MapCityPanelModel.Offers(jobs, cityId);
            _rowCount = Mathf.Min(offers.Count, MaxOfferRows);
            for (var i = 0; i < MaxOfferRows; i++)
            {
                var show = i < _rowCount;
                _rows[i].gameObject.SetActive(show);
                _rowIds[i] = show ? offers[i].ContractId : "";
                if (!show)
                    continue;
                var offer = offers[i];
                _rowTitle[i].text = "→ " + CityName(offer.DestinationCityId);
                var meta = MapDispatchCopy.Money(offer.Reward, offer.Currency, offer.Scale, culture);
                if (offer.Cold)
                    meta = MapDispatchCopy.Join(Line(OpsContent.ColdChain), meta);
                _rowMeta[i].text = meta;
            }

            var ready = jobs.Status == MapJobsStatus.Ready || jobs.Status == MapJobsStatus.Empty;
            _empty.text = !ready ? Line(OpsContent.CityOffersUnavailable) : offers.Count == 0 ? Line(OpsContent.CityOffersEmpty) : "";
            _more.text = offers.Count > MaxOfferRows
                ? MapDispatchCopy.Format(Line(OpsContent.CityOffersMore), (offers.Count - MaxOfferRows).ToString(culture), culture)
                : "";
            var demoOffered = MapDispatchDemo.Active || MapJobsStore.Current.Status == MapJobsStatus.Unconfigured;
            _demo.gameObject.SetActive(demoOffered && !MapDispatchDemo.Active);
            _demoLabel.text = Line(OpsContent.RouteDemoOpen);
            _demoMark.text = MapDispatchDemo.Active ? Line(OpsContent.RouteDemo) : "";
            return opened;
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
        /// Rows are at least one touch target high.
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
            var y = 0f;
            var iconSize = Mathf.Max(font * 1.6f, 20f);
            PlaceIcon(_icon, 0f, y, iconSize);
            y = Stack(_plate, font, FontStyle.Bold, Ink, y + Mathf.Max(0f, (iconSize - font * 1.3f) * 0.5f), 2.6f, iconSize + 8f);
            y = Mathf.Max(y, iconSize);
            var warehouseTop = y + 8f;
            PlaceIcon(_warehouseIcon, 0f, warehouseTop, font * 1.2f);
            y = Stack(_warehouse, font, FontStyle.Bold, _warehouse.color, warehouseTop, 2.6f, font * 1.2f + 6f);
            y = Stack(_hint, Mathf.Max(11, font - 2), FontStyle.Normal, InkMuted, y + 2f, 4f, 0f);
            y = Stack(_demoMark, Mathf.Max(11, font - 2), FontStyle.Bold, MapHudPalette.Accent, y + 8f, 2.6f, 0f);
            y = Stack(_offersTitle, font, FontStyle.Bold, MapHudPalette.Accent, y + 10f, 1.5f, 0f);
            for (var i = 0; i < MaxOfferRows; i++)
            {
                if (!_rows[i].gameObject.activeSelf)
                    continue;
                var rowH = Mathf.Max(touch, 8f + font * 1.25f + (font - 1) * 1.25f + 6f);
                var row = (RectTransform)_rows[i].transform;
                row.anchorMin = new Vector2(0f, 1f);
                row.anchorMax = new Vector2(1f, 1f);
                row.pivot = new Vector2(0f, 1f);
                row.anchoredPosition = new Vector2(0f, -(y + 6f));
                row.sizeDelta = new Vector2(0f, rowH);
                Style(_rowTitle[i], font, FontStyle.Bold, Ink);
                Place(_rowTitle[i].rectTransform, 10f, 4f, font * 1.25f, 8f);
                Style(_rowMeta[i], Mathf.Max(11, font - 1), FontStyle.Normal, InkMuted);
                Place(_rowMeta[i].rectTransform, 10f, 4f + font * 1.25f, (font - 1) * 1.25f, 8f);
                MapManagementLayout.ClipLabel(_rowTitle[i]);
                MapManagementLayout.ClipLabel(_rowMeta[i]);
                y += 6f + rowH;
            }

            y = Stack(_empty, font, FontStyle.Normal, InkMuted, y + 6f, 3.6f, 0f);
            y = Stack(_more, Mathf.Max(11, font - 1), FontStyle.Normal, InkMuted, y + 4f, 1.5f, 0f);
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
                MapManagementLayout.ClipLabel(_demoLabel);
                y += 8f + touch;
            }

            _content.sizeDelta = new Vector2(0f, y + 4f);
            var scrolls = y + 4f > _viewport.rect.height + 1f;
            _scroll.vertical = scrolls;
            if (!scrolls)
                _content.anchoredPosition = Vector2.zero;
        }

        float Stack(Text label, int size, FontStyle style, Color color, float y, float lines, float leftInset)
        {
            var show = !string.IsNullOrEmpty(label.text);
            label.gameObject.SetActive(show);
            if (!show)
                return y;
            Style(label, size, style, color);
            var height = Mathf.Max(size * 1.25f, Mathf.Min(label.preferredHeight + 2f, size * lines));
            Place(label.rectTransform, leftInset, y, height, 0f);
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
            _icon = Icon(_content, "CityIcon", UiIcons.City, MapHudPalette.Accent);
            _plate = Label(_content, "Plate", font);
            _warehouseIcon = Icon(_content, "WarehouseIcon", UiIcons.Warehouse, Ink);
            _warehouse = Label(_content, "Warehouse", font);
            _hint = Label(_content, "WarehouseHint", font);
            _demoMark = Label(_content, "DemoMark", font);
            _offersTitle = Label(_content, "OffersTitle", font);
            for (var i = 0; i < MaxOfferRows; i++)
            {
                var slot = i;
                var row = new GameObject("CityOffer" + i, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                row.hideFlags = HideFlags.DontSave;
                row.transform.SetParent(_content, false);
                var image = row.GetComponent<Image>();
                image.color = Row;
                _rows[i] = row.GetComponent<Button>();
                _rows[i].targetGraphic = image;
                _rows[i].onClick.AddListener(() => TapOffer(slot));
                _rowTitle[i] = Label(row.transform, "Title", font);
                _rowMeta[i] = Label(row.transform, "Meta", font);
                _rowIds[i] = "";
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
