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
            : this(contractId, destinationCityId, reward, currency, scale, cold, optionCount, -1, 0)
        {
        }

        public MapCityOffer(
            string contractId,
            string destinationCityId,
            string reward,
            string currency,
            int scale,
            bool cold,
            int optionCount,
            long durationMs,
            int warehouseBonusBps)
        {
            ContractId = contractId ?? "";
            DestinationCityId = destinationCityId ?? "";
            Reward = reward ?? "";
            Currency = currency ?? "";
            Scale = scale;
            Cold = cold;
            OptionCount = optionCount;
            DurationMs = durationMs < 0 ? -1 : durationMs;
            WarehouseBonusBps = warehouseBonusBps < 0 ? 0 : warehouseBonusBps;
        }

        public string ContractId { get; }
        public string DestinationCityId { get; }
        public string Reward { get; }
        public string Currency { get; }
        public int Scale { get; }
        public bool Cold { get; }
        public int OptionCount { get; }

        /// <summary>The picked route's game time (the shortest until the player picks another); −1 when unknown.</summary>
        public long DurationMs { get; }

        /// <summary>The backend's pinned warehouse bonus on the picked route's settlement, in basis points; 0 when none.</summary>
        public int WarehouseBonusBps { get; }

        public bool HasDuration => DurationMs >= 0;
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
    /// offers whose origin is the city from the contracts snapshot. Nothing is computed; no bonus is derived: the
    /// duration and the warehouse bonus are the backend's values on the picked route (the shortest until the player
    /// picks another, <see cref="MapDispatch.ChosenIndex"/>).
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
                var picked = MapDispatch.ChosenIndex(item);
                var duration = -1L;
                var bonusBps = 0;
                if (picked >= 0)
                {
                    var option = item.RouteOptions[picked];
                    duration = option.HasDuration ? option.DurationMs : -1L;
                    bonusBps = option.Settlement.Present ? option.Settlement.WarehouseBonusBps : 0;
                }

                offers.Add(new MapCityOffer(
                    item.ContractId, item.DestinationCityId, item.Reward, item.Currency, item.Scale, item.ColdChain,
                    item.RouteOptions.Length, duration, bonusBps));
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
    /// After the owner's 2nd İ4 test each card is two lines: "→ destination" (the only text that may end with
    /// "…" until fb13, a cold-cargo icon at its end), then reward · duration, which are never cut. After the 3rd test (12 Dec)
    /// cold cargo is the snowflake icon only (no word) and the route count is a small "2 routes" tag. The panel keeps
    /// its width. A small line under the list explains the warehouse bonus, with the backend's own percentage when the
    /// offers carry one. FB12 (owner test at 5e48160): plate · region break onto two lines (plate, then region) and
    /// the warehouse line wraps instead of ending with "…"; every label is as tall as its lines; a new city opens
    /// scrolled to the top. FB13 (owner decisions 2 and 3, 14 Dec): the cards show no cargo; the destination is never
    /// cut (the route tag moved to line 2); the İ5 city drawing fills the image area when one exists. FB14 (owner test at
    /// 89a0863): on a short viewport (a landscape phone) the image is a square beside plate · region and the jobs title is
    /// not shown, so the first two cards are whole without scrolling; 1920×1080 keeps the full-width image on top.
    /// FB15 (owner, phones only): the warehouse line is a short one-line copy ("Deponuz var"), and the jobs title comes
    /// back small whenever the first two cards stay whole with it.
    /// Banners (15 Dec, owner): the city's painted banner (<see cref="MapCityBanners"/>) fills the image area, cropped
    /// around its landmark; a city without one keeps the İ5 drawing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapCityPanel : MonoBehaviour
    {
        public const int MaxOfferRows = 4;

        /// <summary>The image area's height as a share of the panel width, held between these font multiples.</summary>
        public const float ImageAspect = 0.42f;
        public const float ImageMinFonts = 3.6f;
        public const float ImageMaxFonts = 6.5f;

        /// <summary>
        /// fb14 (owner test at 89a0863): a city panel whose viewport is shorter than this, in points, is a short
        /// viewport (a landscape phone: about 190 pt at 844×390, 230 pt at 932×430; 1920×1080 is about 720 pt). There
        /// the image is a square beside plate · region and the warehouse line, so the first
        /// <see cref="CompactWholeCards"/> cards are seen whole without scrolling.
        /// </summary>
        public const float CompactMaxPoints = 320f;

        /// <summary>fb14: the cards a short viewport shows whole on the first frame.</summary>
        public const int CompactWholeCards = 2;

        /// <summary>The image area across the panel on top (the full layout).</summary>
        internal const int HeadFull = 0;

        /// <summary>fb14: the image a square at the left of plate · region and the warehouse line.</summary>
        internal const int HeadBeside = 1;

        /// <summary>fb14: the image a square at the left of plate · region; the warehouse line across the panel under them.</summary>
        internal const int HeadBesidePlate = 2;

        /// <summary>
        /// fb14: as <see cref="HeadBesidePlate"/>, tighter (the last resort on a 844×390 phone with its insets): the
        /// head's text at the panel's smallest size, small gaps, the drawing with a thinner margin.
        /// </summary>
        internal const int HeadTight = 3;

        /// <summary>
        /// fb14: the short-viewport arrangements, tried in order (largest image first) until the first two cards are
        /// whole without scrolling; the square's side is <see cref="CompactSideFonts"/> font sizes.
        /// </summary>
        static readonly int[] CompactHeads = { HeadBeside, HeadBeside, HeadBesidePlate, HeadBesidePlate, HeadTight };
        static readonly float[] CompactSideFonts = { 3.6f, 3f, 3f, 2.4f, 2.2f };

        /// <summary>fb14: the drawing's margin in the <see cref="HeadTight"/> square, as a share of its side.</summary>
        public const float TightDrawingInset = 0.04f;

        /// <summary>fb14: the compact square never takes more than this share of the panel width.</summary>
        const float CompactSideMaxShare = 0.4f;

        /// <summary>fb14: the gap between the compact square and the text at its right.</summary>
        const float CompactGap = 12f;

        static readonly Color Row = new Color(0.045f, 0.086f, 0.125f, 0.22f);
        static readonly Color Card = new Color(0.060f, 0.110f, 0.160f, 0.55f);
        static readonly Color Frame = new Color(0.045f, 0.086f, 0.125f, 0.38f);
        // İ5: the card colour the city drawings were made and reviewed on (#0C1622, contact sheet).
        static readonly Color DrawingCard = new Color(0.047f, 0.086f, 0.133f, 0.92f);

        /// <summary>İ5: the drawing's margin in the image area, as a share of the area's height.</summary>
        public const float DrawingInset = 0.08f;
        static readonly Color Ink = MapHudPalette.Text;
        static readonly Color InkMuted = MapHudPalette.TextMuted;

        readonly Button[] _rows = new Button[MaxOfferRows];
        readonly Image[] _rowIcon = new Image[MaxOfferRows];
        readonly Text[] _rowTitle = new Text[MaxOfferRows];
        readonly Text[] _rowMeta = new Text[MaxOfferRows];
        readonly string[] _rowIds = new string[MaxOfferRows];
        readonly string[] _rowTitleFull = new string[MaxOfferRows];
        readonly string[] _rowMetaFull = new string[MaxOfferRows];
        readonly Image[] _rowCold = new Image[MaxOfferRows];
        readonly Text[] _rowDuration = new Text[MaxOfferRows];
        readonly string[] _rowReward = new string[MaxOfferRows];
        readonly string[] _rowDurationFull = new string[MaxOfferRows];
        readonly string[] _rowRoutes = new string[MaxOfferRows];
        readonly Image[] _rowTag = new Image[MaxOfferRows];
        readonly Text[] _rowTagLabel = new Text[MaxOfferRows];
        readonly bool[] _rowTagOnTitle = new bool[MaxOfferRows];
        readonly bool[] _rowTagBelow = new bool[MaxOfferRows];
        readonly bool[] _rowColdBelow = new bool[MaxOfferRows];
        readonly bool[] _rowDurationBelow = new bool[MaxOfferRows];
        Image _frame;
        Image _icon;
        Sprite _placeholder;
        bool _drawing;
        RawImage _banner;
        Text _plate;
        Image _warehouseIcon;
        Text _warehouse;
        Text _offersTitle;
        Text _empty;
        Text _more;
        Text _bonus;
        Button _demo;
        Text _demoLabel;
        Text _demoMark;
        RectTransform _viewport;
        RectTransform _content;
        ScrollRect _scroll;
        string _plateFull = "";
        // FB12: the plate and the region apart, so a line too long for the panel breaks between them, never "…".
        string _plateOnly = "";
        string _regionOnly = "";
        string _warehouseFull = "";
        // fb15: the warehouse line on a short viewport (a phone): one short line, no word alone on line 2.
        string _warehouseShort = "";
        string _offersTitleFull = "";
        string _emptyFull = "";
        string _moreFull = "";
        string _bonusFull = "";
        bool _bonusFromBackend;
        string _demoLabelFull = "";
        string _demoMarkFull = "";
        string _cityId = "";
        int _rowCount;
        bool _laidOut;
        // The content width the last Layout fitted the text to (fb9: the panel narrowed after its first layout on
        // the first open, and the lines fitted to the wider panel were cut without "…" and overlapped the tags).
        float _laidOutWidth;
        bool _refitDue;
        // False from the moment the full copy is back on the labels until a Layout fits it again.
        bool _fitted;
        float _layoutTop;
        float _layoutLeft;
        float _layoutRight;
        int _layoutFont;
        int _layoutTitle;
        float _layoutTouch;
        // fb14: the last Layout used a compact head (a short viewport), which one, and where its first two cards end.
        bool _compact;
        int _head;
        float _cardsBottom;
        // fb15: the short viewport's small jobs title is shown, and where the first two cards ended when it was tried.
        bool _compactTitled;
        float _titledCardsBottom;
        Action<string> _openOffer;

        public string CityId => _cityId;
        /// <summary>The image area is shown with a sprite in it (the placeholder or an İ5 drawing).</summary>
        public bool IconVisible => _frame != null && _frame.gameObject.activeSelf
            && (BannerVisible || _icon != null && _icon.gameObject.activeSelf && _icon.sprite != null);
        /// <summary>The image area still holds the neutral placeholder (no İ5 drawing and no banner set).</summary>
        public bool ImageIsPlaceholder => !_drawing && !BannerVisible;
        /// <summary>The city's banner fills the image area (the İ5 drawing under it is hidden).</summary>
        public bool BannerVisible => _banner != null && _banner.gameObject.activeSelf && _banner.texture != null;
        /// <summary>The banner in the image area, or null when the area shows the İ5 drawing or the placeholder.</summary>
        internal Texture BannerTexture => BannerVisible ? _banner.texture : null;
        internal RawImage BannerImage => _banner;
        /// <summary>The sprite in the image area (the city's İ5 drawing, or the placeholder).</summary>
        internal Sprite ImageSprite => _icon != null ? _icon.sprite : null;
        internal Image ImageIcon => _icon;
        public string PlateText => Shown(_plate);
        public string WarehouseText => Shown(_warehouse);
        public string OffersTitle => Shown(_offersTitle);
        public string EmptyText => Shown(_empty);
        public string MoreText => Shown(_more);
        /// <summary>The warehouse bonus line under the jobs (the backend's percentage, or the general hint).</summary>
        public string BonusText => Shown(_bonus);
        /// <summary>The bonus line shows the backend's pinned percentage (not the general hint).</summary>
        public bool BonusFromBackend => _bonusFromBackend && BonusText.Length > 0;
        public int OfferRowCount => _rowCount;
        public bool DemoVisible => _demo != null && _demo.gameObject.activeSelf;
        public bool DemoMarkVisible => _demoMark != null && _demoMark.gameObject.activeSelf;
        public string OfferId(int index) => index >= 0 && index < _rowCount ? _rowIds[index] : "";
        public string OfferTitle(int index) => index >= 0 && index < _rowCount ? _rowTitle[index].text : "";
        public string OfferMeta(int index) => index >= 0 && index < _rowCount ? _rowMeta[index].text : "";
        /// <summary>The card's duration when it needed a line of its own (a very narrow panel); else empty.</summary>
        public string OfferDurationBelow(int index) => index >= 0 && index < _rowCount && _rowDurationBelow[index] ? _rowDuration[index].text : "";
        /// <summary>The card's duration as the backend gave it (wherever it is shown); empty when unknown.</summary>
        public string OfferDuration(int index) => index >= 0 && index < _rowCount ? _rowDurationFull[index] ?? "" : "";
        /// <summary>The card's reward as shown (never cut).</summary>
        public string OfferReward(int index) => index >= 0 && index < _rowCount ? _rowReward[index] ?? "" : "";
        public bool OfferColdVisible(int index) => index >= 0 && index < _rowCount && _rowCold[index].gameObject.activeSelf;
        /// <summary>The card's route-count tag ("2 routes") when shown; empty for one route.</summary>
        public string OfferRoutes(int index) => index >= 0 && index < _rowCount && _rowTag[index].gameObject.activeSelf ? _rowTagLabel[index].text : "";
        /// <summary>True when the route tag sits on line 1. Never since fb13 (owner decision 3: the tag never takes the destination's room).</summary>
        public bool OfferRoutesOnTitleLine(int index) => index >= 0 && index < _rowCount && _rowTagOnTitle[index];

        /// <summary>True when the route tag sits on a short line of its own under reward · duration (see <see cref="LayoutCard"/>).</summary>
        public bool OfferRoutesOnOwnLine(int index) => index >= 0 && index < _rowCount && _rowTagBelow[index];
        /// <summary>fb13: true when the snowflake moved from line 1 to line 2 so the destination stays whole.</summary>
        public bool OfferColdOnLine2(int index) => index >= 0 && index < _rowCount && _rowColdBelow[index] && _rowCold[index].gameObject.activeSelf;
        internal RectTransform OfferColdRect(int index) => index >= 0 && index < MaxOfferRows && _rowCold[index] != null ? _rowCold[index].rectTransform : null;
        internal RectTransform OfferRoutesRect(int index) => index >= 0 && index < MaxOfferRows && _rowTag[index] != null ? _rowTag[index].rectTransform : null;
        internal Text OfferRoutesLabel(int index) => index >= 0 && index < MaxOfferRows ? _rowTagLabel[index] : null;
        internal Button OfferButton(int index) => index >= 0 && index < MaxOfferRows ? _rows[index] : null;
        internal RectTransform OfferRect(int index) => index >= 0 && index < MaxOfferRows && _rows[index] != null ? (RectTransform)_rows[index].transform : null;
        internal RectTransform Viewport => _viewport;
        internal RectTransform ImageRect => _frame != null ? _frame.rectTransform : null;
        /// <summary>fb14: the last layout put the image beside plate · region (a short viewport).</summary>
        internal bool CompactHead => _compact;
        /// <summary>fb14: the arrangement of the last layout (<see cref="HeadFull"/>, <see cref="HeadBeside"/>, <see cref="HeadBesidePlate"/> or <see cref="HeadTight"/>).</summary>
        internal int Head => _head;
        /// <summary>fb15: the last compact layout shows the small jobs title (it fitted with the first two cards whole).</summary>
        internal bool CompactTitled => _compact && _compactTitled;
        /// <summary>
        /// fb15: where the first two cards ended, from the content's top, when the last compact layout tried the small
        /// jobs title with its arrangement (beyond the viewport when the title was left out).
        /// </summary>
        internal float TitledCardsBottom => _titledCardsBottom;
        /// <summary>fb14: where the first two cards of the last layout end, from the content's top.</summary>
        internal float CardsBottom => _cardsBottom;
        internal Text PlateLabel => _plate;
        internal Text WarehouseLabel => _warehouse;
        internal Text OffersTitleLabel => _offersTitle;
        internal Text EmptyLabel => _empty;
        internal Text OfferTitleLabel(int index) => index >= 0 && index < MaxOfferRows ? _rowTitle[index] : null;
        internal Text OfferMetaLabel(int index) => index >= 0 && index < MaxOfferRows ? _rowMeta[index] : null;
        internal Text OfferDurationLabel(int index) => index >= 0 && index < MaxOfferRows ? _rowDuration[index] : null;
        internal Text BonusLabel => _bonus;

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
            Listen();
        }

        /// <summary>
        /// Hears the reads, the demo and route picks that change the open panel. Also called when the panel is shown:
        /// Unity skips OnEnable in Edit mode, and the -=/+= pairs keep one handler each.
        /// </summary>
        void Listen()
        {
            MapJobsContractsRead.Applied -= Repaint;
            MapJobsContractsRead.Applied += Repaint;
            MapFacilityWarehouseRead.Applied -= Repaint;
            MapFacilityWarehouseRead.Applied += Repaint;
            MapDispatchDemo.Changed -= Repaint;
            MapDispatchDemo.Changed += Repaint;
            // A route pick changes the card's duration (the picked route's game time).
            MapDispatch.Changed -= Repaint;
            MapDispatch.Changed += Repaint;
            Font.textureRebuilt -= OnFontRebuilt;
            Font.textureRebuilt += OnFontRebuilt;
        }

        void OnDisable()
        {
            MapJobsContractsRead.Applied -= Repaint;
            MapFacilityWarehouseRead.Applied -= Repaint;
            MapDispatchDemo.Changed -= Repaint;
            MapDispatch.Changed -= Repaint;
            Font.textureRebuilt -= OnFontRebuilt;
        }

        // fb9: on the first open the font atlas did not hold the panel's glyphs at the sizes the fit tried, so the
        // lines measured short and were left uncut; once the atlas is rebuilt the next frame fits them again.
        void OnFontRebuilt(Font font)
        {
            _refitDue = true;
        }

        void LateUpdate()
        {
            RefitIfStale();
        }

        /// <summary>
        /// fb9: fits the copy again with the shell's last layout when it is not fitted to the panel as drawn: new copy
        /// came without a layout (the first open showed whole lines cut at the edge, with no "…", over the route
        /// tags), the width changed, or the font atlas was rebuilt. Returns whether it laid out.
        /// </summary>
        internal bool RefitIfStale()
        {
            if (!_laidOut || _content == null || string.IsNullOrEmpty(_cityId) || !gameObject.activeSelf)
                return false;
            if (!_refitDue && _fitted && Mathf.Abs(Mathf.Max(1f, _content.rect.width) - _laidOutWidth) <= 0.5f)
                return false;
            _refitDue = false;
            Layout(_layoutTop, _layoutLeft, _layoutRight, _layoutFont, _layoutTitle, _layoutTouch);
            return true;
        }

        /// <summary>Whether the labels hold copy fitted by the last layout (tests read it).</summary>
        internal bool Fitted => _fitted;

        void Repaint()
        {
            if (this == null || !isActiveAndEnabled || string.IsNullOrEmpty(_cityId))
                return;
            Present(_cityId);
            // New data can add or drop cards: place and fit them again with the shell's last layout.
            if (_laidOut)
                Layout(_layoutTop, _layoutLeft, _layoutRight, _layoutFont, _layoutTitle, _layoutTouch);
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
            _frame.color = _drawing || BannerVisible ? DrawingCard : Frame;
            // The drawing is a centred square, the placeholder sits inset: the next frame lays it out again (fb9).
            _refitDue = true;
        }

        /// <summary>
        /// Puts <paramref name="banner"/> (the city's painted banner) across the image area over the İ5 drawing, or takes
        /// it away when null (the drawing or the placeholder shows again). Presentation only.
        /// </summary>
        public void SetCityBanner(Texture2D banner)
        {
            _banner.texture = banner;
            _banner.gameObject.SetActive(banner != null);
            _icon.gameObject.SetActive(banner == null);
            _frame.color = banner != null || _drawing ? DrawingCard : Frame;
            _refitDue = true;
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
            if (opened)
                Listen();
            _cityId = cityId;
            // İ5: the city's drawing (loaded once per plate by MapCityIcons), else the placeholder.
            if (opened)
            {
                SetCityImage(MapCityIcons.Get(cityId));
                // The city's banner when it has one (15 Dec, owner), over the drawing.
                SetCityBanner(MapCityBanners.Get(cityId));
            }
            var culture = LocaleService.CurrentCulture;
            var plate = MapDispatchCopy.Format(Line(OpsContent.CityPlate), city.Plate, culture);
            var region = Line(MapDispatchCopy.RegionKey(city.Region));
            _plateOnly = plate;
            _regionOnly = region;
            _plateFull = MapDispatchCopy.Join(plate, region);
            // FB12: a new city opens at the top (the image, then the plate row), never at an old scroll.
            if (opened)
                ScrollToTop();
            switch (MapCityPanelModel.Warehouse(MapWarehouseStore.Current, cityId))
            {
                case MapCityWarehouse.Owned:
                    _warehouseFull = Line(OpsContent.CityWarehouseYes);
                    _warehouseShort = Line(OpsContent.CityWarehouseYesShort);
                    _warehouse.color = MapHudPalette.Accent;
                    break;
                case MapCityWarehouse.None:
                    _warehouseFull = Line(OpsContent.CityWarehouseNo);
                    _warehouseShort = Line(OpsContent.CityWarehouseNoShort);
                    _warehouse.color = Ink;
                    break;
                default:
                    _warehouseFull = Line(OpsContent.CityWarehouseUnknown);
                    _warehouseShort = _warehouseFull;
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
                _rowDurationBelow[i] = false;
                if (!show)
                {
                    _rowTitleFull[i] = "";
                    _rowMetaFull[i] = "";
                    _rowReward[i] = "";
                    _rowDurationFull[i] = "";
                    _rowRoutes[i] = "";
                    _rowCold[i].gameObject.SetActive(false);
                    _rowTag[i].gameObject.SetActive(false);
                    continue;
                }

                // Line 1: the destination, the cold icon at its end. Line 2: reward · duration (never cut). The
                // route count is a small tag (Layout puts it beside reward · duration, or on line 1 when that is full):
                // "2 rota" for a choice, "Tek rota" for a job with one route (fb4), none when the job has no options.
                var offer = offers[i];
                _rowTitleFull[i] = "→ " + CityName(offer.DestinationCityId);
                _rowReward[i] = MapDispatchCopy.Money(offer.Reward, offer.Currency, offer.Scale, culture);
                _rowDurationFull[i] = offer.HasDuration ? MapDispatchCopy.Duration(offer.DurationMs, culture) : "";
                _rowRoutes[i] = RoutesTag(offer.OptionCount, culture);
                _rowMetaFull[i] = MapDispatchCopy.Join(_rowReward[i], _rowDurationFull[i]);
                _rowCold[i].gameObject.SetActive(offer.Cold && _rowCold[i].sprite != null);
                _rowTag[i].gameObject.SetActive(_rowRoutes[i].Length > 0);
            }

            var ready = jobs.Status == MapJobsStatus.Ready || jobs.Status == MapJobsStatus.Empty;
            _emptyFull = !ready ? Line(OpsContent.CityOffersUnavailable) : offers.Count == 0 ? Line(OpsContent.CityOffersEmpty) : "";
            _moreFull = offers.Count > MaxOfferRows
                ? MapDispatchCopy.Format(Line(OpsContent.CityOffersMore), (offers.Count - MaxOfferRows).ToString(culture), culture)
                : "";
            _bonusFull = BonusCopy(offers, culture, out _bonusFromBackend);
            _bonus.color = _bonusFromBackend ? MapHudPalette.Accent : InkMuted;
            var demoOffered = MapDispatchDemo.Active || MapJobsStore.Current.Status == MapJobsStatus.Unconfigured;
            _demo.gameObject.SetActive(demoOffered && !MapDispatchDemo.Active);
            _demoLabelFull = Line(OpsContent.RouteDemoOpen);
            _demoMarkFull = MapDispatchDemo.Active ? Line(OpsContent.RouteDemo) : "";
            ApplyFullText();
            return opened;
        }

        void ScrollToTop()
        {
            if (_scroll != null)
                _scroll.StopMovement();
            if (_content != null)
                _content.anchoredPosition = Vector2.zero;
        }

        /// <summary>The route tag of a city card: "N rota" for a choice, "Tek rota" for one route, none without options.</summary>
        static string RoutesTag(int optionCount, System.Globalization.CultureInfo culture)
        {
            if (optionCount > 1)
                return MapDispatchCopy.Format(Line(OpsContent.CityOfferRoutes), optionCount.ToString(culture), culture);
            return optionCount == 1 ? Line(OpsContent.CityOfferSingleRoute) : "";
        }

        /// <summary>The unfitted copy back on the labels (Layout fits it to the current width).</summary>
        void ApplyFullText()
        {
            _fitted = false;
            _plate.text = _plateFull;
            _warehouse.text = _warehouseFull;
            _offersTitle.text = _offersTitleFull;
            _empty.text = _emptyFull;
            _more.text = _moreFull;
            _bonus.text = _bonusFull;
            _demoLabel.text = _demoLabelFull;
            _demoMark.text = _demoMarkFull;
            for (var i = 0; i < MaxOfferRows; i++)
            {
                _rowTitle[i].text = _rowTitleFull[i] ?? "";
                _rowMeta[i].text = _rowMetaFull[i] ?? "";
                _rowDuration[i].text = "";
                _rowTagLabel[i].text = _rowRoutes[i] ?? "";
            }
        }

        /// <summary>
        /// The bonus line (owner decision on the 2nd İ4 test): the backend's pinned warehouse bonus of the offers
        /// leaving the city, as one percentage or the lowest–highest when they differ (cold jobs without a cold room
        /// get less); without one the general hint. Display only: the value is the settlement's
        /// <c>warehouseBonusBps</c>, nothing is computed.
        /// </summary>
        static string BonusCopy(List<MapCityOffer> offers, System.Globalization.CultureInfo culture, out bool fromBackend)
        {
            fromBackend = false;
            var low = int.MaxValue;
            var high = 0;
            for (var i = 0; i < offers.Count; i++)
            {
                var bps = offers[i].WarehouseBonusBps;
                if (bps <= 0)
                    continue;
                low = Mathf.Min(low, bps);
                high = Mathf.Max(high, bps);
            }

            if (high <= 0)
                return Line(OpsContent.CityWarehouseHint);
            fromBackend = true;
            var share = Share(high, culture);
            if (low < high)
                share = Share(low, culture) + "–" + share;
            return MapDispatchCopy.Format(Line(OpsContent.CityWarehouseBonus), share, culture);
        }

        static string Share(int bps, System.Globalization.CultureInfo culture)
        {
            bps = Mathf.Min(bps, 100000);
            return LocalizedFormatting.SignedPercent(bps / 10000.0, culture, bps % 100 == 0 ? 0 : 1);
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
            _laidOut = true;
            _layoutTop = top;
            _layoutLeft = left;
            _layoutRight = right;
            _layoutFont = font;
            _layoutTitle = title;
            _layoutTouch = touch;
            if (!gameObject.activeSelf)
                return;
            // This layout fits the copy as drawn now (a new drawing from SetCityImage included): the next frame need
            // not lay it out again unless the font atlas is rebuilt while it measures (OnFontRebuilt sets it again).
            _refitDue = false;
            ApplyFullText();
            var small = Mathf.Max(11, font - 1);
            var min = Mathf.Max(11, font - 3);
            var width = Mathf.Max(1f, _content.rect.width);
            _laidOutWidth = width;

            // fb14 (owner test at 89a0863): on a short viewport (a landscape phone) the full-width image area left room
            // for one card only. There the image is a square beside the text and the jobs title is not shown (the cards
            // name their destinations); the first arrangement of CompactHeads that lets the first two cards be seen
            // whole without scrolling is kept, the largest image first (CompactPanel).
            _compact = CompactPanel(_viewport.rect.height, touch);
            _compactTitled = false;
            _titledCardsBottom = 0f;
            float y;
            if (!_compact)
            {
                y = LayoutHead(width, Mathf.Clamp(width * ImageAspect, font * ImageMinFonts, font * ImageMaxFonts), HeadFull, font, small, min);
                y = LayoutBody(y, TitleFull, font, small, min, touch);
            }
            else
            {
                // fb15 (owner): the jobs title comes back on a phone as a small title when the first two cards stay
                // whole with it; the image keeps its size first (each arrangement is tried with the title, then
                // without it), so the title never shrinks the drawing.
                y = 0f;
                for (var step = 0; step < CompactHeads.Length; step++)
                {
                    var side = Mathf.Min(font * CompactSideFonts[step], width * CompactSideMaxShare);
                    var head = LayoutHead(width, side, CompactHeads[step], font, small, min);
                    y = LayoutBody(head, TitleSmall, font, small, min, touch);
                    _titledCardsBottom = _cardsBottom;
                    if (_cardsBottom <= _viewport.rect.height + 0.5f)
                    {
                        _compactTitled = true;
                        break;
                    }

                    y = LayoutBody(head, TitleNone, font, small, min, touch);
                    if (_cardsBottom <= _viewport.rect.height + 0.5f)
                        break;
                }
            }

            _content.sizeDelta = new Vector2(0f, y + 4f);
            var scrolls = y + 4f > _viewport.rect.height + 1f;
            _scroll.vertical = scrolls;
            if (!scrolls)
                _content.anchoredPosition = Vector2.zero;
            _fitted = true;
        }

        /// <summary>
        /// The image area, plate · region and the warehouse line; returns their bottom. <see cref="HeadFull"/> puts a
        /// full-width area <paramref name="imageSize"/> high on top. On a short viewport (fb14) the image is a
        /// <paramref name="imageSize"/> square at the left: <see cref="HeadBeside"/> has plate · region and the
        /// warehouse line at its right, <see cref="HeadBesidePlate"/> only plate · region, with the warehouse line
        /// across the panel under them.
        /// </summary>
        float LayoutHead(float width, float imageSize, int head, int font, int small, int min)
        {
            _head = head;
            var square = head != HeadFull;
            var tight = head == HeadTight;
            var frame = _frame.rectTransform;
            frame.anchorMin = new Vector2(0f, 1f);
            frame.anchorMax = square ? new Vector2(0f, 1f) : new Vector2(1f, 1f);
            frame.pivot = square ? new Vector2(0f, 1f) : new Vector2(0.5f, 1f);
            frame.anchoredPosition = Vector2.zero;
            frame.sizeDelta = square ? new Vector2(imageSize, imageSize) : new Vector2(0f, imageSize);
            var slotWidth = square ? imageSize : width;
            // The banner fills the whole slot, cropped (never stretched) around its landmark on the right third.
            var bannerRect = _banner.rectTransform;
            bannerRect.anchorMin = Vector2.zero;
            bannerRect.anchorMax = Vector2.one;
            bannerRect.offsetMin = Vector2.zero;
            bannerRect.offsetMax = Vector2.zero;
            if (_banner.texture != null)
                _banner.uvRect = MapCityBanners.Crop(_banner.texture.width, _banner.texture.height, slotWidth, imageSize);
            var iconRect = _icon.rectTransform;
            if (_drawing)
            {
                // İ5: the square drawing centred in the slot at the slot's height less a margin, never stretched.
                var side = Mathf.Min(slotWidth, imageSize) * (1f - 2f * (tight ? TightDrawingInset : DrawingInset));
                iconRect.anchorMin = new Vector2(0.5f, 0.5f);
                iconRect.anchorMax = new Vector2(0.5f, 0.5f);
                iconRect.pivot = new Vector2(0.5f, 0.5f);
                iconRect.sizeDelta = new Vector2(side, side);
                iconRect.anchoredPosition = Vector2.zero;
            }
            else
            {
                var inset = imageSize * 0.22f;
                iconRect.anchorMin = Vector2.zero;
                iconRect.anchorMax = Vector2.one;
                iconRect.pivot = new Vector2(0.5f, 0.5f);
                iconRect.offsetMin = new Vector2(inset, inset);
                iconRect.offsetMax = new Vector2(-inset, -inset);
            }

            // FB12 (owner test at 5e48160): "Plate 06 · Central Ana…" and "Your warehouse is…" were cut. Plate · region
            // is one line when it fits, else the plate on line 1 and the region on line 2; the warehouse line and the
            // jobs title wrap at words. No line of the panel ends with "…" except a card's destination.
            var left = square ? imageSize + CompactGap : 0f;
            var plateSize = tight ? min : font;
            var y = PairAt(_plate, _plateOnly, _regionOnly, _plateFull, plateSize, min, FontStyle.Bold, Ink, square ? 0f : imageSize + 8f, left);
            if (head == HeadBesidePlate || tight)
            {
                y = Mathf.Max(y, imageSize);
                left = 0f;
            }

            var warehouseTop = y + (tight ? 2f : 4f);
            var warehouseSize = tight ? min : small;
            var iconSize = font * 1.15f;
            PlaceIcon(_warehouseIcon, left, warehouseTop + Mathf.Max(0f, (warehouseSize * 1.3f - iconSize) * 0.5f), iconSize);
            // fb15 (owner): on a short viewport "Burada deponuz var" wrapped and left "var" alone on line 2; there the
            // short copy ("Deponuz var") stands on one line, stepping down to the panel's smallest size before it
            // would wrap at a word. The full layout keeps the whole sentence.
            y = square
                ? PairAt(_warehouse, "", "", _warehouseShort, warehouseSize, min, FontStyle.Normal, _warehouse.color, warehouseTop, left + iconSize + 6f)
                : WordsAt(_warehouse, _warehouseFull, warehouseSize, min, FontStyle.Normal, _warehouse.color, warehouseTop, left + iconSize + 6f);
            y = Mathf.Max(y, warehouseTop + iconSize);
            return square ? Mathf.Max(y, imageSize) : y;
        }

        /// <summary>The jobs title of the full layout (1920×1080): the panel's font, 12 units under the head.</summary>
        const int TitleFull = 0;

        /// <summary>fb15: the jobs title of a short viewport: small (the cards' readable floor), 6 units under the head.</summary>
        const int TitleSmall = 1;

        /// <summary>fb14: no jobs title (a short viewport where it would push the second card out of view).</summary>
        const int TitleNone = 2;

        /// <summary>
        /// Everything under the head from <paramref name="y"/>: the demo mark, the jobs title (<paramref name="title"/>:
        /// <see cref="TitleFull"/>, the small <see cref="TitleSmall"/> or none on a short viewport), the cards, the
        /// empty, "+N more" and bonus lines and the demo button. Returns the bottom and sets <see cref="_cardsBottom"/>.
        /// </summary>
        float LayoutBody(float y, int title, int font, int small, int min, float touch)
        {
            // The card's second line may step down further than the other lines (never under 12 pt), so the
            // reward and the duration are never cut on a narrow landscape phone.
            var metaMin = Mathf.Min(small, Mathf.Max(Mathf.Max(11, font - 6), Mathf.CeilToInt(MapJobsLayout.MinReadablePoints * touch / MapCommandLayout.MinTouchPixels)));
            if (title == TitleFull || _demoMarkFull.Length > 0)
                y = WordsAt(_demoMark, _demoMarkFull, small, min, FontStyle.Bold, MapHudPalette.Accent, y + 6f);
            else
                _demoMark.gameObject.SetActive(false);
            if (title == TitleFull)
            {
                y = WordsAt(_offersTitle, _offersTitleFull, font, min, FontStyle.Bold, MapHudPalette.Accent, y + 12f);
            }
            else if (title == TitleSmall)
            {
                y = WordsAt(_offersTitle, _offersTitleFull, metaMin, metaMin, FontStyle.Bold, MapHudPalette.Accent, y + 6f);
            }
            else
            {
                // fb14: no jobs title on a short viewport; its rect waits, empty, where the cards start.
                _offersTitle.gameObject.SetActive(false);
                Place(_offersTitle.rectTransform, 0f, y, 0f, 0f);
            }
            var shown = 0;
            _cardsBottom = y;
            for (var i = 0; i < MaxOfferRows; i++)
            {
                if (!_rows[i].gameObject.activeSelf)
                    continue;
                y += 6f + LayoutCard(i, y + 6f, font, small, min, metaMin, touch);
                if (++shown <= CompactWholeCards)
                    _cardsBottom = y;
            }

            y = WordsAt(_empty, _emptyFull, font, min, FontStyle.Normal, InkMuted, y + 6f);
            y = WordsAt(_more, _moreFull, small, min, FontStyle.Normal, InkMuted, y + 4f);
            y = WordsAt(_bonus, _bonusFull, small, min, FontStyle.Normal, _bonus.color, y + 6f);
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

            return y;
        }

        /// <summary>
        /// fb14: true when a panel whose viewport is <paramref name="viewportHeight"/> canvas units high is a short
        /// viewport (shorter than <see cref="CompactMaxPoints"/> points; <paramref name="touch"/> is 44 points in
        /// canvas units, as in MapJobsLayout.CompactDetail).
        /// </summary>
        internal static bool CompactPanel(float viewportHeight, float touch)
        {
            return viewportHeight > 1f && viewportHeight / MapJobsLayout.CanvasPerPoint(touch) < CompactMaxPoints;
        }

        /// <summary>
        /// One job card at <paramref name="top"/>, two lines (owner feedback on the 2nd and 3rd İ4 tests). Line 1: truck
        /// icon, "→ destination" and the cold-cargo icon at its end (no cold word). fb13 (owner decision 3, 14 Dec): the
        /// destination is never cut and never ends with "…" and nothing else shares line 1; when the whole name does not
        /// fit beside the snowflake at the card's readable floor, the snowflake moves to line 2 (right of the route tag).
        /// Line 2 from the card's left edge: reward · duration, never cut, with the route-count tag at its
        /// right; line 2 and the tag step down together to <paramref name="metaMin"/> to stay side by side. Only when
        /// even that does not fit, the tag takes a short line of its own at the right under line 2, and when reward ·
        /// duration alone does not fit at <paramref name="metaMin"/> the duration takes a line of its own. The card shows
        /// no cargo (owner decision 2). Returns the card height.
        /// </summary>
        float LayoutCard(int i, float top, int font, int small, int min, int metaMin, float touch)
        {
            const float pad = 8f;
            const float tagGap = 6f;
            var titleH = font * 1.3f;
            var metaH = small * 1.3f;
            var row = (RectTransform)_rows[i].transform;
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(1f, 1f);
            row.pivot = new Vector2(0f, 1f);
            row.anchoredPosition = new Vector2(0f, -top);
            row.sizeDelta = new Vector2(0f, row.sizeDelta.y);

            // The route tag: a small chip, its text whole.
            var tagOn = _rowTag[i].gameObject.activeSelf && !string.IsNullOrEmpty(_rowRoutes[i]);
            var tagLabel = _rowTagLabel[i];
            var tagSize = Mathf.Max(metaMin, small - 2);
            if (tagOn)
            {
                Style(tagLabel, tagSize, FontStyle.Bold, InkMuted);
                tagLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
                tagLabel.verticalOverflow = VerticalWrapMode.Overflow;
                tagLabel.alignment = TextAnchor.MiddleCenter;
                tagLabel.text = _rowRoutes[i];
            }

            var meta = _rowMeta[i];
            Style(meta, small, FontStyle.Normal, InkMuted);
            Place(meta.rectTransform, pad, 0f, metaH, pad);
            meta.horizontalOverflow = HorizontalWrapMode.Overflow;
            var width = meta.rectTransform.rect.width;

            // fb13 (owner decision 3): line 1 is the destination alone, whole. The snowflake stays at its end while the
            // whole name fits beside it at the card's readable floor; otherwise the snowflake moves to line 2 with the
            // route tag, so the name is never cut.
            var iconSize = font * 1.1f;
            var coldOn = _rowCold[i].gameObject.activeSelf;
            var floor = Mathf.Min(min, metaMin);
            var title = _rowTitle[i];
            Style(title, floor, FontStyle.Bold, Ink);
            var coldBelow = coldOn && width - iconSize - 6f - (iconSize + 6f) < MapTextFit.Width(title, _rowTitleFull[i] ?? "");
            _rowColdBelow[i] = coldBelow;

            // Line 2: reward · duration whole, with the route tag (and a moved snowflake) at its right: both step down
            // together to metaMin to stay side by side. Only when even that does not fit does the tag (and snowflake)
            // take a short line of its own under line 2.
            var reward = _rowReward[i] ?? "";
            var duration = _rowDurationFull[i] ?? "";
            var basic = MapDispatchCopy.Join(reward, duration);
            var clusterOn = tagOn || coldBelow;
            string shown = null;
            var metaSize = small;
            var beside = false;
            if (clusterOn && basic.Length > 0)
            {
                for (var size = small; size >= metaMin && !beside; size--)
                {
                    meta.fontSize = size;
                    if (MapTextFit.Width(meta, basic) + tagGap + ClusterWidth(i, tagOn, coldBelow, Mathf.Min(tagSize, size), size) > width)
                        continue;
                    beside = true;
                    shown = basic;
                    metaSize = size;
                }
            }

            if (!beside)
            {
                meta.fontSize = small;
                shown = basic.Length == 0 ? "" : (MapTextFit.Width(meta, basic) <= width ? basic : null);
                for (var size = small - 1; shown == null && size >= metaMin; size--)
                {
                    meta.fontSize = size;
                    if (MapTextFit.Width(meta, basic) <= width)
                    {
                        shown = basic;
                        metaSize = size;
                    }
                }
            }

            _rowDurationBelow[i] = shown == null && duration.Length > 0;
            if (shown == null)
            {
                // Very narrow: the reward alone on line 2 and the duration whole on a line of its own.
                shown = reward;
                metaSize = Fit(meta, reward, small, metaMin, width);
            }

            meta.fontSize = metaSize;
            meta.text = shown;

            // FB7: the tag stays small wherever it goes: never larger than line 2 (its text whole).
            tagSize = Mathf.Min(tagSize, metaSize);
            var tagH = tagSize * 1.35f;
            var tagW = 0f;
            if (tagOn)
            {
                tagLabel.fontSize = tagSize;
                tagW = MapTextFit.Width(tagLabel, _rowRoutes[i]) + tagSize;
            }

            var coldSize = coldBelow ? metaSize * 1.15f : iconSize;
            var clusterW = clusterOn ? ClusterWidth(i, tagOn, coldBelow, tagSize, metaSize) : 0f;
            var clusterH = Mathf.Max(tagOn ? tagH : 0f, coldBelow ? coldSize : 0f);
            var label = _rowDuration[i];
            var durationSize = _rowDurationBelow[i] ? Fit(label, duration, small, metaMin, width) : small;
            var extraH = _rowDurationBelow[i] ? durationSize * 1.3f : 0f;

            _rowTagBelow[i] = tagOn && !beside;
            _rowTagOnTitle[i] = false;
            var clusterLineH = clusterOn && !beside ? clusterH + 4f : 0f;
            var rowH = Mathf.Max(touch, pad + titleH + metaH + extraH + clusterLineH + pad);
            row.sizeDelta = new Vector2(0f, rowH);
            var textTop = (rowH - titleH - metaH - extraH - clusterLineH) * 0.5f;
            Place(meta.rectTransform, pad, textTop + titleH, metaH, beside ? pad + clusterW + tagGap : pad);
            label.gameObject.SetActive(_rowDurationBelow[i]);
            if (_rowDurationBelow[i])
            {
                Style(label, durationSize, FontStyle.Normal, InkMuted);
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                label.text = duration;
                Place(label.rectTransform, pad, textTop + titleH + metaH, extraH, pad);
            }

            // Line 1: icon, destination, the snowflake at the end (unless it moved to line 2). Nothing else.
            var iconTop = textTop + (titleH - iconSize) * 0.5f;
            PlaceIcon(_rowIcon[i], pad, iconTop, iconSize);
            var titleRight = pad;
            if (coldOn && !coldBelow)
            {
                PlaceRight(_rowCold[i].rectTransform, pad, iconTop, iconSize, iconSize);
                titleRight += iconSize + 6f;
            }

            // The cluster at the right of line 2 (or of its own line under it): the tag, then the snowflake.
            var lineTop = beside ? textTop + titleH : textTop + titleH + metaH + extraH + 4f;
            var lineH = beside ? metaH : clusterH;
            var right = pad;
            if (coldBelow)
            {
                PlaceRight(_rowCold[i].rectTransform, right, lineTop + (lineH - coldSize) * 0.5f, coldSize, coldSize);
                right += coldSize + tagGap;
            }

            if (tagOn)
                PlaceRight(_rowTag[i].rectTransform, right, lineTop + (lineH - tagH) * 0.5f, tagW, tagH);

            Place(title.rectTransform, pad + iconSize + 6f, textTop, titleH, titleRight);
            Style(title, font, FontStyle.Bold, Ink);
            DestinationLine(title, _rowTitleFull[i] ?? "", font, 11);
            return rowH;
        }

        /// <summary>The route tag (at <paramref name="chip"/>) and a moved snowflake (at <paramref name="size"/>) side by side.</summary>
        float ClusterWidth(int i, bool tagOn, bool coldBelow, int chip, int size)
        {
            var w = 0f;
            if (tagOn)
            {
                _rowTagLabel[i].fontSize = chip;
                w += MapTextFit.Width(_rowTagLabel[i], _rowRoutes[i]) + chip;
            }

            if (coldBelow)
                w += (w > 0f ? 6f : 0f) + size * 1.15f;
            return w;
        }

        static void PlaceRight(RectTransform rect, float right, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(-right, -y);
        }

        /// <summary>
        /// fb13 (owner decision 3): the destination is never cut. It steps down from <paramref name="size"/> towards
        /// <paramref name="floor"/> until it fits line 1 (the snowflake has already made room at the card's readable
        /// floor); it is always shown whole, never with "…" (<see cref="DestinationFits"/> tells whether it fits).
        /// </summary>
        static void DestinationLine(Text label, string text, int size, int floor)
        {
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.text = text;
            Fit(label, text, size, Mathf.Min(size, floor), label.rectTransform.rect.width);
        }

        /// <summary>The card's destination is drawn whole inside line 1's room (tests read it).</summary>
        internal bool DestinationFits(int index)
        {
            if (index < 0 || index >= _rowCount)
                return false;
            var title = _rowTitle[index];
            return title.text == (_rowTitleFull[index] ?? "")
                && MapTextFit.Width(title, title.text) <= title.rectTransform.rect.width + 0.5f;
        }

        /// <summary>The largest size from <paramref name="size"/> down to <paramref name="min"/> at which the text fits one line.</summary>
        static int Fit(Text label, string text, int size, int min, float width)
        {
            label.fontSize = size;
            while (size > min && MapTextFit.Width(label, text) > width)
                label.fontSize = --size;
            return size;
        }

        /// <summary>
        /// FB12: two parts (plate, region) at <paramref name="y"/>: on one line joined when that fits at
        /// <paramref name="size"/> down to <paramref name="min"/>, else <paramref name="first"/> on line 1 and
        /// <paramref name="second"/> on line 2 (each wrapped at words). Never "…".
        /// </summary>
        float PairAt(Text label, string first, string second, string joined, int size, int min, FontStyle style, Color color, float y, float leftInset = 0f)
        {
            var show = !string.IsNullOrEmpty(joined);
            label.gameObject.SetActive(show);
            if (!show)
                return y;
            Style(label, size, style, color);
            Place(label.rectTransform, leftInset, y, size * 1.3f, 0f);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            var width = label.rectTransform.rect.width;
            for (var s = size; s >= Mathf.Min(size, min); s--)
            {
                label.fontSize = s;
                if (MapTextFit.Width(label, joined) <= width)
                {
                    label.text = joined;
                    return Settle(label, y, leftInset);
                }
            }

            var broken = string.IsNullOrEmpty(first) || string.IsNullOrEmpty(second) ? joined : first + "\n" + second;
            return WordsAt(label, broken, size, min, style, color, y, leftInset);
        }

        /// <summary>
        /// Wrapped text at <paramref name="y"/> that never breaks inside a word, as many lines as it needs (FB12: no
        /// line is dropped or cut); <paramref name="leftInset"/> leaves room for an icon.
        /// </summary>
        float WordsAt(Text label, string text, int size, int min, FontStyle style, Color color, float y, float leftInset = 0f)
        {
            var show = !string.IsNullOrEmpty(text);
            label.gameObject.SetActive(show);
            if (!show)
                return y;
            Style(label, size, style, color);
            Place(label.rectTransform, leftInset, y, size * 1.3f, 0f);
            MapTextFit.Words(label, text, size, min);
            return Settle(label, y, leftInset);
        }

        /// <summary>
        /// FB12: the label as tall as its generated lines (at least 1.3 × its size), so neither the top of a line nor
        /// a whole line is ever cut, and nothing is truncated. Returns the bottom.
        /// </summary>
        static float Settle(Text label, float y, float leftInset)
        {
            label.verticalOverflow = VerticalWrapMode.Overflow;
            var height = Mathf.Max(label.fontSize * 1.3f, TextHeight(label) + 2f);
            Place(label.rectTransform, leftInset, y, height, 0f);
            return y + height;
        }

        /// <summary>The height <paramref name="label"/>'s text takes at its rect width, in rect units, as it draws it.</summary>
        internal static float TextHeight(Text label)
        {
            if (label == null || label.font == null || string.IsNullOrEmpty(label.text))
                return 0f;
            var width = label.horizontalOverflow == HorizontalWrapMode.Wrap ? label.rectTransform.rect.width : 0f;
            var settings = label.GetGenerationSettings(new Vector2(width, 0f));
            var unit = label.pixelsPerUnit > 0.0001f ? label.pixelsPerUnit : 1f;
            return label.cachedTextGeneratorForLayout.GetPreferredHeight(label.text, settings) / unit;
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
            var banner = new GameObject("CityBanner", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            banner.hideFlags = HideFlags.DontSave;
            banner.transform.SetParent(frame.transform, false);
            _banner = banner.GetComponent<RawImage>();
            _banner.raycastTarget = false;
            banner.SetActive(false);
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
                _rowDuration[i] = Label(row.transform, "DurationLine", font);
                _rowDuration[i].gameObject.SetActive(false);
                _rowCold[i] = Icon(row.transform, "Cold", UiIcons.ColdChain, MapJobsView.ColdInk);
                _rowCold[i].gameObject.SetActive(false);
                var tag = new GameObject("Routes", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                tag.hideFlags = HideFlags.DontSave;
                tag.transform.SetParent(row.transform, false);
                _rowTag[i] = tag.GetComponent<Image>();
                _rowTag[i].color = Frame;
                _rowTag[i].raycastTarget = false;
                _rowTagLabel[i] = Label(tag.transform, "Label", font);
                var tagText = _rowTagLabel[i].rectTransform;
                tagText.anchorMin = Vector2.zero;
                tagText.anchorMax = Vector2.one;
                tagText.offsetMin = Vector2.zero;
                tagText.offsetMax = Vector2.zero;
                tag.SetActive(false);
                _rowIds[i] = "";
                _rowTitleFull[i] = "";
                _rowMetaFull[i] = "";
                row.SetActive(false);
            }

            _empty = Label(_content, "Empty", font);
            _more = Label(_content, "More", font);
            _bonus = Label(_content, "WarehouseBonus", font);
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
