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
            int warehouseBonusBps,
            string cargoId = "",
            string quantity = "",
            string unit = "")
        {
            CargoId = cargoId ?? "";
            Quantity = quantity ?? "";
            Unit = unit ?? "";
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

        /// <summary>The backend's cargo id, quantity and unit (visual identity step 5: the card's second line); empty when absent.</summary>
        public string CargoId { get; }
        public string Quantity { get; }
        public string Unit { get; }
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
                    item.RouteOptions.Length, duration, bonusBps, item.CargoId, item.Quantity, item.Unit));
            }

            return offers;
        }
    }


    /// <summary>
    /// The city panel's body in the right-hand glass panel, under the city name (visual identity step 5, approved
    /// 16 Dec; art direction guide section 7). From the top: the plate and region badges beside the city name, on
    /// the header's one line; the city's banner, whole (768:328, never cropped, nothing drawn on it); the warehouse
    /// row, one line (your warehouse with its ramps, the backend's bonus as a badge and the fleet totals, or one
    /// quiet line; no row at all while the warehouse read has not arrived); one quiet line with the cargo the city
    /// is known for (open and locked cities; the city read's, no line without it; where the cards leave it no room, on
    /// a phone, it stands beside the smaller banner instead); the jobs title with their count and
    /// the "All jobs" link; the job cards, which scroll; and the
    /// one primary button, fixed at the bottom. A card is two lines: "origin › destination" over cargo · weight,
    /// with the reward (the only amber text) over the duration at its right. Tapping a card selects it and previews
    /// its route on the map; the button opens the selected job. The first card is selected when the panel opens.
    /// Rules: the button is always in view; when the panel opens the first two cards are whole and the next one
    /// shows its top, so the list reads as one that scrolls. To keep that on a short screen the jobs title goes
    /// first, then the banner is drawn smaller (still whole), centred in a thin glass frame like a card, so the
    /// room beside it reads as meant. As the list is scrolled up the banner folds into a
    /// thin strip (cropped around its middle, nothing drawn on it) and the list takes the room; back at the top
    /// the banner is whole again. The destination is never cut (fb13), the reward and the duration are never cut.
    /// Nothing is computed: every number is the backend's. While there is no backend session the panel offers the
    /// route demo, like the Jobs panel.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapCityPanel : MonoBehaviour
    {
        public const int MaxOfferRows = 4;

        /// <summary>The banner's shape (the painted banners are 768×328); the slot keeps it, so nothing is cropped.</summary>
        public const float BannerAspect = 768f / 328f;

        /// <summary>The smallest the banner is drawn, as a share of the panel's inner width, to keep the first card whole.</summary>
        public const float BannerMinShare = 0.6f;

        /// <summary>The header the shell draws above this body, in points: 6 pt, the 24 pt city name with the badges beside it, 6 pt.</summary>
        public const float HeadTopPoints = 6f;
        public const float HeadNamePoints = 24f;
        public const float BodyTopPoints = HeadTopPoints + HeadNamePoints + UiMetrics.GapCards;

        /// <summary>The close button's room at the right of the header, in points.</summary>
        public const float CloseRoomPoints = 34f;

        /// <summary>The room the city name leaves for the plate badge beside it, in points (the gap and a two-digit plate).</summary>
        public const float PlateRoomPoints = 36f;

        /// <summary>The gap between the city name and the first badge, in points.</summary>
        public const float BadgeGapPoints = 8f;

        /// <summary>The banner folded by the scrolled list: a strip this high, in points.</summary>
        public const float BannerStripPoints = 36f;

        /// <summary>
        /// The cards that are whole when the panel opens, and how much of the next one shows under them, in points:
        /// 20 where there is room, and down to 14 before the banner is drawn smaller for it.
        /// </summary>
        public const int OpenWholeCards = 2;
        public const float OpenPeekPoints = 20f;
        public const float OpenPeekMinPoints = 14f;

        /// <summary>The glass frame around a banner that is drawn narrower than the panel, in points.</summary>
        public const float BannerFramePoints = 3f;

        /// <summary>
        /// How far above the "Go" button the list fades out, in points: the card cut off there dissolves instead of
        /// ending in half a line of text. Only while there are jobs further down to scroll to.
        /// </summary>
        public const float ListFadePoints = 14f;

        /// <summary>The warehouse row in the warehouse city, in points.</summary>
        public const float DepotRowPoints = 22f;

        /// <summary>The gap between the warehouse row and the line with the city's typical cargo, in points.</summary>
        public const float TypicalGapPoints = 2f;

        /// <summary>The gap between a phone's banner and the typical cargo beside it, in points.</summary>
        public const float TypicalSideGapPoints = 8f;

        /// <summary>
        /// The least room beside the banner for the typical cargo, in points: the longest Turkish name on one line. The
        /// narrower panel of a 16:9 or 4:3 screen has less, and keeps the line under the warehouse row for every city.
        /// </summary>
        public const float TypicalSideMinPoints = 98f;

        const float BottomPadPoints = 8f;
        const float CardPadPoints = 10f;
        const float CardGapPoints = 8f;
        const float WellPoints = 20f;
        const float WellIconPoints = 13f;
        const float CountIconPoints = 15f;
        const float ColdPoints = 14f;
        const float PillPoints = 15f;
        const string PreviewPrefix = "city/";

        /// <summary>fb14's short-panel limit in points; only <see cref="CompactPanel"/> and its test read it now.</summary>
        public const float CompactMaxPoints = 320f;
        public const int CompactWholeCards = OpenWholeCards;

        /// <summary>İ5: the drawing's margin in the image area, as a share of the area's height.</summary>
        public const float DrawingInset = 0.08f;

        static readonly UiTextStyle DepotName = new UiTextStyle(13f, 16f, true, MapHudPalette.Ink);
        static readonly UiTextStyle DepotCount = new UiTextStyle(13f, 16f, true, MapHudPalette.Ink);
        static readonly UiTextStyle BonusBadge = new UiTextStyle(12f, 18f, true, MapHudPalette.Cyan);
        static readonly UiTextStyle CardMeta = new UiTextStyle(12f, 14f, false, MapHudPalette.InkSecondary);
        static readonly UiTextStyle Pill = new UiTextStyle(12f, 14f, true, MapHudPalette.Ink);

        // A selected card: one tone lighter than a card, with the cyan line (#28465C at 78 % in the drawings).
        static readonly Color SelectedCard = Selected();

        readonly Button[] _rows = new Button[MaxOfferRows];
        readonly Image[] _rowFill = new Image[MaxOfferRows];
        readonly Image[] _rowLine = new Image[MaxOfferRows];
        readonly Image[] _rowSelected = new Image[MaxOfferRows];
        readonly Image[] _rowIcon = new Image[MaxOfferRows];
        readonly Text[] _rowOrigin = new Text[MaxOfferRows];
        readonly Text[] _rowArrow = new Text[MaxOfferRows];
        readonly Text[] _rowTitle = new Text[MaxOfferRows];
        readonly Text[] _rowMeta = new Text[MaxOfferRows];
        readonly Text[] _rowRewardLabel = new Text[MaxOfferRows];
        readonly Image[] _rowClock = new Image[MaxOfferRows];
        readonly string[] _rowIds = new string[MaxOfferRows];
        readonly string[] _rowTitleFull = new string[MaxOfferRows];
        readonly string[] _rowMetaFull = new string[MaxOfferRows];
        readonly string[] _rowCargo = new string[MaxOfferRows];
        readonly string[] _rowWeight = new string[MaxOfferRows];
        readonly Image[] _rowCold = new Image[MaxOfferRows];
        readonly Text[] _rowDuration = new Text[MaxOfferRows];
        readonly string[] _rowReward = new string[MaxOfferRows];
        readonly string[] _rowDurationFull = new string[MaxOfferRows];
        readonly Image[] _rowTag = new Image[MaxOfferRows];
        readonly Text[] _rowTagLabel = new Text[MaxOfferRows];
        Image _frame;
        Image _frameLine;
        Image _frameCard;
        Image _frameCardLine;
        Image _icon;
        Sprite _placeholder;
        bool _drawing;
        RawImage _banner;
        Image _plateBadge;
        Text _plate;
        Image _regionBadge;
        Text _region;
        Image _warehouseWell;
        Image _warehouseIcon;
        Text _warehouse;
        UiLevelTag _warehouseTag;
        Text _ramps;
        Text _typical;
        RectTransform _typicalSide;
        CanvasGroup _typicalSideGroup;
        Text _typicalSideTitle;
        Text _typicalSideNames;
        Image _truckIcon;
        Text _truckCount;
        Image _driverIcon;
        Text _driverCount;
        Image _bonusBadge;
        Image _bonusLine;
        Text _bonus;
        Text _offersTitle;
        Image _countPill;
        Text _count;
        Button _allJobs;
        Text _allJobsLabel;
        Text _empty;
        Text _more;
        Button _go;
        Text _goLabel;
        // The locked city's two prices and its pack (25 Dec design round); only while MapPackShopStore has a read.
        Text _openTitle;
        UiLevelTag _openTitleTag;
        Button _goGold;
        Text _goGoldLabel;
        RawImage _goGoldSign;
        Button _packRow;
        Text _packRowLabel;
        Text _packRowArrow;
        RectTransform _packRowThumb;
        string _packRowThumbId = "";
        Button _demo;
        Text _demoLabel;
        Text _demoMark;
        RectTransform _viewport;
        RectTransform _content;
        RectTransform _depot;
        ScrollRect _scroll;
        string _plateFull = "";
        string _plateOnly = "";
        string _regionOnly = "";
        string _originFull = "";
        MapCityWarehouse _warehouseState;
        string _warehouseFull = "";
        string _rampsFull = "";
        string _typicalFull = "";
        string _typicalDry = "";
        string _typicalCold = "";
        string _typicalTitleFull = "";
        float _typicalSideHeight;
        bool _typicalBeside;
        string _truckFull = "";
        string _driverFull = "";
        string _offersTitleFull = "";
        string _countFull = "";
        string _allJobsFull = "";
        string _emptyFull = "";
        string _moreFull = "";
        string _bonusFull = "";
        string _bonusShort = "";
        bool _bonusFromBackend;
        string _goFull = "";
        bool _goldOffered;
        string _openTitleFull = "";
        string _goldFull = "";
        string _packFull = "";
        string _packId = "";
        Action<string> _openPack;
        Action _openGold;
        bool _demoShown;
        // Ş10: the backend's city state says this city is not open; the primary button is "Unlock · price".
        bool _locked;
        bool _levelGated;
        string _demoLabelFull = "";
        string _demoMarkFull = "";
        string _cityId = "";
        string _selectedId = "";
        int _rowCount;
        bool _laidOut;
        // The width the last Layout fitted the text to (fb9: the panel narrowed after its first layout on the first
        // open, and lines fitted to the wider panel were left cut).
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
        float _badgeStart = -1f;
        float _builtUnit;
        float _cardsBottom;
        float _bannerShare = 1f;
        bool _titleShown;
        // The banner as the last layout drew it for the open panel, and what the scrolled list folds it to; the
        // warehouse row follows under it. Canvas units.
        float _bannerOpen;
        float _bannerOpenWidth;
        float _bannerStrip;
        float _bannerFrame;
        float _depotGap;
        float _bannerNow;
        float _bodyWidth;
        float _depotHeight;
        float _layoutGap;
        float _openList;
        float _appliedScroll = -1f;
        RectMask2D _listMask;
        float _listFade;
        float _listFadeNow;
        int _listSoftness = -1;
        Action<string> _openOffer;
        Action _openJobs;

        public string CityId => _cityId;
        /// <summary>The image area is shown with a picture in it (the banner, an İ5 drawing or the placeholder).</summary>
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
        /// <summary>The plate badge and the region badge as shown ("06 · Central Anatolia Region").</summary>
        public string PlateText => MapDispatchCopy.Join(Shown(_plate), Shown(_region));
        public string WarehouseText => Shown(_warehouse);
        /// <summary>"Known for: dry cargo · cold cargo" as shown; "" when the city read has none for the city.</summary>
        public string TypicalText => _typicalBeside ? Shown(_typicalSideTitle) + "\n" + Shown(_typicalSideNames) : Shown(_typical);
        /// <summary>The typical cargo stands beside the banner: no room for its line over the job cards.</summary>
        internal bool TypicalBeside => _typicalBeside;
        internal RectTransform TypicalSide => _typicalSide;
        internal Text TypicalSideNames => _typicalSideNames;
        internal float TypicalSideAlpha => _typicalSideGroup != null ? _typicalSideGroup.alpha : 0f;
        /// <summary>The ramps beside "Your warehouse" (the backend's count); empty when it is not known.</summary>
        public string RampsText => Shown(_ramps);
        /// <summary>The player's trucks and drivers, shown in the warehouse city only; empty elsewhere.</summary>
        public string TruckCountText => Shown(_truckCount);
        public string DriverCountText => Shown(_driverCount);
        public string OffersTitle => Shown(_offersTitle);
        public string OffersCountText => Shown(_count);
        public string EmptyText => Shown(_empty);
        public string MoreText => Shown(_more);
        /// <summary>The warehouse bonus badge (the backend's percentage); empty when the offers carry none.</summary>
        public string BonusText => Shown(_bonus);
        /// <summary>The bonus badge shows the backend's pinned percentage.</summary>
        public bool BonusFromBackend => _bonusFromBackend && BonusText.Length > 0;
        public int OfferRowCount => _rowCount;
        public bool DemoVisible => _demo != null && _demo.gameObject.activeSelf;
        public bool DemoMarkVisible => _demoMark != null && _demoMark.gameObject.activeSelf;
        public string OfferId(int index) => index >= 0 && index < _rowCount ? _rowIds[index] : "";
        /// <summary>The card's destination as shown (never cut).</summary>
        public string OfferTitle(int index) => index >= 0 && index < _rowCount ? _rowTitle[index].text : "";
        /// <summary>The card's origin ("Ankara"); empty when the origin made room for the destination.</summary>
        public string OfferOrigin(int index) => index >= 0 && index < _rowCount ? Shown(_rowOrigin[index]) : "";
        /// <summary>The card's second line: cargo · weight.</summary>
        public string OfferMeta(int index) => index >= 0 && index < _rowCount ? _rowMeta[index].text : "";
        /// <summary>The duration never takes a line of its own any more; always empty.</summary>
        public string OfferDurationBelow(int index) => "";
        /// <summary>The card's duration as the backend gave it; empty when unknown.</summary>
        public string OfferDuration(int index) => index >= 0 && index < _rowCount ? _rowDurationFull[index] ?? "" : "";
        /// <summary>The card's reward as shown (never cut).</summary>
        public string OfferReward(int index) => index >= 0 && index < _rowCount ? _rowReward[index] ?? "" : "";
        public bool OfferColdVisible(int index) => index >= 0 && index < _rowCount && _rowCold[index].gameObject.activeSelf;
        /// <summary>The card shows no route-count tag any more (the route is chosen on the job screen); always empty.</summary>
        public string OfferRoutes(int index) => "";
        public bool OfferRoutesOnTitleLine(int index) => false;
        public bool OfferRoutesOnOwnLine(int index) => false;
        public bool OfferColdOnLine2(int index) => false;
        /// <summary>The card is the selected one (cyan line): the primary button opens it.</summary>
        public bool OfferSelected(int index) => index >= 0 && index < _rowCount && _rowIds[index] == _selectedId && _selectedId.Length > 0;
        /// <summary>The selected card, or −1 when there is none.</summary>
        public int SelectedIndex
        {
            get
            {
                for (var i = 0; i < _rowCount; i++)
                {
                    if (_rowIds[i] == _selectedId && _selectedId.Length > 0)
                        return i;
                }

                return -1;
            }
        }

        /// <summary>The primary button ("Go to job") is shown.</summary>
        /// <summary>Ş10: the backend's city state says this city is not open; the button unlocks it.</summary>
        public bool Locked => _locked;

        /// <summary>Locked and below the city's level: the button reads "opens at level N" and is off.</summary>
        public bool LevelGated => _levelGated;

        /// <summary>The city's own line is the level tag: below its level, and no second price that says it.</summary>
        bool LevelOnRow => _levelGated && !_goldOffered && _warehouseState != MapCityWarehouse.Owned && _warehouseFull.Length > 0;

        internal UiLevelTag WarehouseTag => _warehouseTag;
        internal UiLevelTag OpenTitleTag => _openTitleTag;
        public bool GoVisible => _go != null && _go.gameObject.activeSelf;
        public string GoText => GoVisible && _goLabel != null ? _goLabel.text : "";
        internal Button GoButton => _go;
        internal Button AllJobsButton => _allJobs;
        internal RectTransform OfferColdRect(int index) => index >= 0 && index < MaxOfferRows && _rowCold[index] != null ? _rowCold[index].rectTransform : null;
        internal RectTransform OfferRoutesRect(int index) => index >= 0 && index < MaxOfferRows && _rowTag[index] != null ? _rowTag[index].rectTransform : null;
        internal Text OfferRoutesLabel(int index) => index >= 0 && index < MaxOfferRows ? _rowTagLabel[index] : null;
        internal Button OfferButton(int index) => index >= 0 && index < MaxOfferRows ? _rows[index] : null;
        internal RectTransform OfferRect(int index) => index >= 0 && index < MaxOfferRows && _rows[index] != null ? (RectTransform)_rows[index].transform : null;
        /// <summary>The part of the panel the cards scroll in (between the fixed head and the fixed button).</summary>
        internal RectTransform Viewport => _viewport;
        internal RectTransform ImageRect => _frame != null ? _frame.rectTransform : null;
        /// <summary>The banner as drawn, as a share of the panel's inner width (1 unless a short screen needed the room).</summary>
        internal float BannerShare => _bannerShare;
        /// <summary>The jobs title row is shown (it goes first when a short screen needs the room for the first card).</summary>
        internal bool TitleShown => _titleShown;
        /// <summary>The first card is whole inside the list without scrolling.</summary>
        internal bool FirstCardWhole => _rowCount > 0 && _viewport != null
            && ((RectTransform)_rows[0].transform).sizeDelta.y <= _openList + 0.5f;
        /// <summary>The list's height under the warehouse row while the panel is not scrolled, in canvas units.</summary>
        internal float OpenListHeight => _openList;
        /// <summary>The banner's height as drawn now, when the panel opens, and folded to its strip; canvas units.</summary>
        internal float BannerHeight => _bannerNow;
        internal float BannerOpenHeight => _bannerOpen;
        internal float BannerStripHeight => _bannerStrip;
        /// <summary>How far the list is scrolled, and how far it can be; canvas units.</summary>
        internal float Scrolled => _content != null ? Mathf.Max(0f, _content.anchoredPosition.y) : 0f;
        internal float ScrollRange => _content != null && _viewport != null
            ? Mathf.Max(0f, _content.sizeDelta.y - _viewport.rect.height)
            : 0f;
        internal RectTransform DepotRow => _depot;
        /// <summary>How far above its lower edge the list fades out right now, in canvas units; 0 at the list's end.</summary>
        internal float ListFade => _listFadeNow;
        internal RectMask2D ListMask => _listMask;
        /// <summary>The banner is drawn narrower than the panel, in its glass frame.</summary>
        internal bool BannerFramed => _bannerFrame > 0f;
        internal RectTransform BannerFrameRect => _frameCard != null ? _frameCard.rectTransform : null;
        /// <summary>Where the first two cards of the last layout end, from the list's top.</summary>
        internal float CardsBottom => _cardsBottom;
        internal Text PlateLabel => _plate;
        internal Text RegionLabel => _region;
        internal Text WarehouseLabel => _warehouse;
        internal Text TypicalLabel => _typical;
        internal Text OffersTitleLabel => _offersTitle;
        internal Text EmptyLabel => _empty;
        internal Text OfferTitleLabel(int index) => index >= 0 && index < MaxOfferRows ? _rowTitle[index] : null;
        internal Text OfferMetaLabel(int index) => index >= 0 && index < MaxOfferRows ? _rowMeta[index] : null;
        internal Text OfferRewardLabel(int index) => index >= 0 && index < MaxOfferRows ? _rowRewardLabel[index] : null;
        internal Text OfferDurationLabel(int index) => index >= 0 && index < MaxOfferRows ? _rowDuration[index] : null;
        internal Text BonusLabel => _bonus;

        public static MapCityPanel Create(RectTransform parent, Font font, Action<string> openOffer, Action openJobs = null, Action<string> openPack = null, Action openGold = null)
        {
            var item = new GameObject("CityPanel", typeof(RectTransform));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var panel = item.AddComponent<MapCityPanel>();
            panel._openOffer = openOffer;
            panel._openJobs = openJobs;
            panel._openPack = openPack;
            panel._openGold = openGold;
            panel.Build();
            item.SetActive(false);
            return panel;
        }

        void OnEnable()
        {
            Listen();
            // Switched on again with the map (it stays loaded behind the other screens): an open city shows the
            // reads as they are now, not as they were when the map was hidden.
            if (Application.isPlaying)
                Repaint();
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
            // Ş10: a city opened (or the state arrived) while its panel is open.
            MapCityStore.Changed -= Repaint;
            MapCityStore.Changed += Repaint;
            MapPackShopStore.Changed -= Repaint;
            MapPackShopStore.Changed += Repaint;
            // The line over the prices names the ad's half price while one can be watched.
            AdRewards.Changed -= Repaint;
            AdRewards.Changed += Repaint;
            // The level gate follows the backend's level (a level-up while the panel is open).
            MapCompanyEconomyRead.Applied -= Repaint;
            MapCompanyEconomyRead.Applied += Repaint;
            Font.textureRebuilt -= OnFontRebuilt;
            Font.textureRebuilt += OnFontRebuilt;
        }

        void OnDisable()
        {
            MapJobsContractsRead.Applied -= Repaint;
            MapFacilityWarehouseRead.Applied -= Repaint;
            MapDispatchDemo.Changed -= Repaint;
            MapDispatch.Changed -= Repaint;
            MapCityStore.Changed -= Repaint;
            MapPackShopStore.Changed -= Repaint;
            AdRewards.Changed -= Repaint;
            MapCompanyEconomyRead.Applied -= Repaint;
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
        /// came without a layout, the width changed, or the font atlas was rebuilt. Returns whether it laid out.
        /// </summary>
        internal bool RefitIfStale()
        {
            if (!_laidOut || _content == null || string.IsNullOrEmpty(_cityId) || !gameObject.activeSelf)
                return false;
            if (!_refitDue && _fitted && Mathf.Abs(Mathf.Max(1f, ((RectTransform)transform).rect.width) - _laidOutWidth) <= 0.5f)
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
            _selectedId = "";
            // The selected card's route goes with the panel; a route the job screen put up is not ours to take down.
            if (MapRoutePreview.Key.StartsWith(PreviewPrefix, StringComparison.Ordinal))
                MapRoutePreview.Clear();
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
            _icon.color = _drawing ? Color.white : MapHudPalette.InkMuted;
            // The drawing is a centred square, the placeholder sits inset: the next frame lays it out again (fb9).
            _refitDue = true;
        }

        /// <summary>
        /// Puts <paramref name="banner"/> (the city's painted banner) in the image area over the İ5 drawing, or takes
        /// it away when null (the drawing or the placeholder shows again). Presentation only.
        /// </summary>
        public void SetCityBanner(Texture2D banner)
        {
            _banner.texture = banner;
            _banner.gameObject.SetActive(banner != null);
            _icon.gameObject.SetActive(banner == null);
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
            _plateOnly = city.Plate ?? "";
            _regionOnly = Line(MapDispatchCopy.RegionKey(city.Region));
            _plateFull = MapDispatchCopy.Join(_plateOnly, _regionOnly);
            _originFull = MapCities.Name(city, LocaleService.CurrentCode);
            // FB12: a new city opens at the top, never at an old scroll.
            if (opened)
            {
                ScrollToTop();
                _selectedId = "";
            }

            var warehouses = MapWarehouseStore.Current;
            _warehouseState = MapCityPanelModel.Warehouse(warehouses, cityId);
            _rampsFull = "";
            _truckFull = "";
            _driverFull = "";
            switch (_warehouseState)
            {
                case MapCityWarehouse.Owned:
                    _warehouseFull = Line(OpsContent.CityWarehouseOwn);
                    _rampsFull = RampsCopy(warehouses, cityId, culture);
                    FleetCopy(culture);
                    break;
                case MapCityWarehouse.None:
                    _warehouseFull = Line(OpsContent.CityWarehouseNo);
                    break;
                default:
                    // The warehouse read has not arrived: no row at all, and the banner takes the room (owner, 16 Dec).
                    _warehouseFull = "";
                    break;
            }

            // Ş10: a locked city says so on the warehouse row, with the backend's level; its button unlocks it.
            var cities = MapCityStore.Current;
            _locked = MapCityUnlockCopy.IsLocked(cities, cityId, out var cityTerms) && cityTerms.HasPrice;
            if (_locked && _warehouseState != MapCityWarehouse.Owned)
                _warehouseFull = MapDispatchCopy.Format(Line(OpsContent.CityLocked), cityTerms.RequiredLevel.ToString(culture), culture);

            // City character: the cargo the city is known for, in open and locked cities alike.
            var typical = MapCargoCopy.TryTypical(cities, cityId, Line, out _typicalDry, out _typicalCold);
            _typicalFull = typical ? MapDispatchCopy.Format(Line(OpsContent.CityTypical), _typicalDry, _typicalCold, culture) : "";
            _typicalTitleFull = typical ? Line(OpsContent.CityTypicalTitle) : "";

            _offersTitleFull = Line(OpsContent.CityOffers);
            _allJobsFull = _openJobs != null ? Line(OpsContent.CityAllJobs) : "";
            _levelGated = _locked && MapCityUnlockCopy.BelowLevel(MapCompanyStore.HasTrusted, MapCompanyStore.Economy.Level, cityTerms.RequiredLevel);
            _goFull = _levelGated
                ? MapDispatchCopy.Format(Line(OpsContent.CityUnlockAtLevel), cityTerms.RequiredLevel.ToString(culture), culture)
                : _locked
                ? MapDispatchCopy.Format(Line(OpsContent.CityUnlock), MapDispatchCopy.Money(cityTerms.PriceMinor, cities.Currency, cities.Scale, culture), culture)
                : Line(OpsContent.CityGoToJob);
            PresentGold(cities, cityTerms, culture);
            ApplyGoState();
            var jobs = MapDispatch.Jobs;
            var offers = MapCityPanelModel.Offers(jobs, cityId);
            _rowCount = Mathf.Min(offers.Count, MaxOfferRows);
            _countFull = offers.Count > 0 ? offers.Count.ToString(culture) : "";
            var selectedShown = false;
            for (var i = 0; i < MaxOfferRows; i++)
            {
                var show = i < _rowCount;
                _rows[i].gameObject.SetActive(show);
                _rowIds[i] = show ? offers[i].ContractId : "";
                if (!show)
                {
                    _rowTitleFull[i] = "";
                    _rowMetaFull[i] = "";
                    _rowCargo[i] = "";
                    _rowWeight[i] = "";
                    _rowReward[i] = "";
                    _rowDurationFull[i] = "";
                    _rowCold[i].gameObject.SetActive(false);
                    continue;
                }

                // Line 1: origin › destination, the cold icon at its end. Line 2: cargo · weight. At the right the
                // reward over the duration (the picked route's game time). All of it is the backend's.
                var offer = offers[i];
                _rowTitleFull[i] = CityName(offer.DestinationCityId);
                _rowMetaFull[i] = CargoCopy(offer, culture, out _rowCargo[i], out _rowWeight[i]);
                _rowReward[i] = MapDispatchCopy.Money(offer.Reward, offer.Currency, offer.Scale, culture);
                _rowDurationFull[i] = offer.HasDuration ? MapDispatchCopy.Duration(offer.DurationMs, culture) : "";
                _rowCold[i].gameObject.SetActive(offer.Cold && _rowCold[i].sprite != null);
                selectedShown |= _rowIds[i] == _selectedId && _selectedId.Length > 0;
            }

            // The first card is selected when the panel opens, and when the selected job is gone.
            if (!selectedShown)
                _selectedId = _rowCount > 0 ? _rowIds[0] : "";
            PreviewSelected();

            var ready = jobs.Status == MapJobsStatus.Ready || jobs.Status == MapJobsStatus.Empty;
            // Akış 10 (owner): a locked city has no jobs for the player yet, read or not: it says how to get them,
            // never "Jobs aren't loaded".
            _emptyFull = _locked && offers.Count == 0 ? Line(OpsContent.CityLockedJobs)
                : !ready ? Line(OpsContent.CityOffersUnavailable)
                : offers.Count == 0 ? Line(OpsContent.CityOffersEmpty)
                : "";
            _moreFull = offers.Count > MaxOfferRows
                ? MapDispatchCopy.Format(Line(OpsContent.CityOffersMore), (offers.Count - MaxOfferRows).ToString(culture), culture)
                : "";
            _bonusFull = BonusCopy(offers, culture, out _bonusShort, out _bonusFromBackend);
            var demoOffered = MapDispatchDemo.Active || MapJobsStore.Current.Status == MapJobsStatus.Unconfigured;
            // A locked city's foot has its price: no place for the demo's button there.
            _demoShown = demoOffered && !MapDispatchDemo.Active && !_locked;
            _demoLabelFull = Line(OpsContent.RouteDemoOpen);
            _demoMarkFull = MapDispatchDemo.Active ? Line(OpsContent.RouteDemo) : "";
            if (_demo != null)
                _demo.gameObject.SetActive(_demoShown);
            ApplyFullText();
            return opened;
        }

        /// <summary>
        /// The locked city's second price and its pack: "Open this city" over the two prices, LGC and Gold, and the row that
        /// names the pack with the city in it. The level is the LGC price's alone (CITY_UNLOCK_CONTRACT); every amount is
        /// the backend's. Nothing of it without a Gold wallet, or where the wallet does not reach and no Gold is for sale: the
        /// one button stays as it was.
        /// </summary>
        void PresentGold(MapCitySnapshot cities, LogistiCore.Backend.ClientCityTerms terms, System.Globalization.CultureInfo culture)
        {
            var shop = MapPackShopStore.Current;
            _goldOffered = _locked && shop.SellsCities && (shop.Ready || shop.GoldBalance >= shop.CityGoldPrice);
            _openTitleFull = "";
            _goldFull = "";
            _packFull = "";
            _packId = "";
            if (!_goldOffered)
                return;
            _goldFull = MapPackCopy.Gold(shop.CityGoldPrice);
            _goFull = MapDispatchCopy.Money(terms.PriceMinor, cities.Currency, cities.Scale, culture);
            _openTitleFull = _levelGated
                ? MapDispatchCopy.Format(Line(OpsContent.CityLgcAtLevel), terms.RequiredLevel.ToString(culture), culture)
                : Line(terms.AdPriceMinor.Length > 0 && AdRewards.TryOffer(LogistiCore.Backend.ClientAdPlacements.CityHalfPrice, out _) ? OpsContent.CityOpenTitleAd : OpsContent.CityOpenTitle);
            // The level is the LGC price's alone, so with two prices the city's own line only says that it is locked.
            if (_warehouseState != MapCityWarehouse.Owned)
                _warehouseFull = Line(OpsContent.CityLockedPlain);
            var pack = shop.PackOf(_cityId);
            if (pack == null)
                return;
            _packId = pack.PackId;
            _packFull = MapPackCopy.Fill(OpsContent.CityInPack, MapPackCopy.Name(pack.PackId));
        }

        public bool GoldOffered => _goldOffered;
        public string PackText => _goldOffered ? _packFull : "";
        internal Button GoldButton => _goGold;
        internal Button PackButton => _packRow;
        internal Text OpenTitleLabel => _openTitle;

        /// <summary>
        /// The Gold price: the confirmation, or, where the wallet does not reach, the Shop at its Gold. Nothing opens by
        /// itself: only this tap leads there.
        /// </summary>
        public bool TapGold()
        {
            if (!_goldOffered)
                return false;
            var shop = MapPackShopStore.Current;
            if (shop.GoldBalance >= shop.CityGoldPrice)
                return MapCityUnlockDialog.Open(transform, _cityId, true) != null;
            if (_openGold == null)
                return false;
            _openGold.Invoke();
            return true;
        }

        /// <summary>The pack row: the Shop with the pack's window.</summary>
        public bool TapPack()
        {
            if (!_goldOffered || _packId.Length == 0 || _openPack == null)
                return false;
            _openPack.Invoke(_packId);
            return true;
        }

        void ScrollToTop()
        {
            if (_scroll != null)
                _scroll.StopMovement();
            if (_content != null)
                _content.anchoredPosition = Vector2.zero;
            ApplyScroll();
        }

        /// <summary>Scrolls the list to <paramref name="offset"/> canvas units from its top (tests and captures).</summary>
        internal void ScrollTo(float offset)
        {
            if (_content == null)
                return;
            if (_scroll != null)
                _scroll.StopMovement();
            _content.anchoredPosition = new Vector2(0f, Mathf.Clamp(offset, 0f, ScrollRange));
            ApplyScroll();
        }

        void OnScrolled(Vector2 position)
        {
            ApplyScroll();
        }

        /// <summary>
        /// The banner and the warehouse row for the list's scroll: the first stretch of a scroll folds the banner
        /// towards its strip, and the warehouse row follows under it, so the cards move with the finger and the
        /// list's window grows. Runs while the list scrolls: no layout, no text, nothing allocated.
        /// </summary>
        void ApplyScroll()
        {
            if (!_laidOut || _frame == null || _content == null || _bannerOpen <= 0f)
                return;
            var scrolled = Mathf.Max(0f, _content.anchoredPosition.y);
            if (Mathf.Approximately(scrolled, _appliedScroll))
                return;
            _appliedScroll = scrolled;
            var fold = Mathf.Max(0f, _bannerOpen - _bannerStrip);
            var folded = Mathf.Min(fold, scrolled);
            var progress = fold > 0.01f ? folded / fold : 0f;
            var height = _bannerOpen - folded;
            // A banner drawn narrower than the panel widens to the panel as it folds, and its frame thins away.
            var widen = progress;
            if (_typicalBeside)
            {
                // The typical cargo beside it stays as long as the banner is as high as its text, then it goes at
                // once (a list may rest anywhere, so never half faded) and only then the banner widens over its place.
                var stays = fold > 0.01f ? Mathf.Clamp01((_bannerOpen - _typicalSideHeight) / fold) : 1f;
                widen = Mathf.InverseLerp(stays, 1f, progress);
                _typicalSideGroup.alpha = progress <= stays ? 1f : 0f;
                _typicalSide.anchoredPosition = new Vector2(_typicalSide.anchoredPosition.x, -Mathf.Max(0f, height - _typicalSideHeight) * 0.5f);
            }

            var width = Mathf.Lerp(_bannerOpenWidth, _bodyWidth, widen);
            var frame = _bannerFrame * (1f - progress);
            _bannerNow = height;
            var x = _typicalBeside ? 0f : (_bodyWidth - width) * 0.5f;
            Box(_frameCard.rectTransform, x, 0f, width, height);
            Box(_frameCardLine.rectTransform, x, 0f, width, height);
            var pictureWidth = width - frame * 2f;
            var pictureHeight = height - frame * 2f;
            Box(_frame.rectTransform, x + frame, frame, pictureWidth, pictureHeight);
            Box(_frameLine.rectTransform, x + frame, frame, pictureWidth, pictureHeight);
            // The slot has the banner's shape while the panel is not scrolled, so the whole picture shows; folded,
            // the picture is fitted around its middle instead of being squeezed.
            if (_banner.texture != null)
                _banner.uvRect = MapCityBanners.Crop(_banner.texture.width, _banner.texture.height, pictureWidth, pictureHeight);
            var side = pictureHeight * (_drawing ? 1f - 2f * DrawingInset : 0.5f);
            _icon.rectTransform.sizeDelta = new Vector2(side, side);
            Box(_depot, 0f, height + _layoutGap, _bodyWidth, _depotHeight);
            ApplyFade(scrolled);
        }

        /// <summary>
        /// The fade along the list's lower edge: as long as the jobs still to scroll to, at most
        /// <see cref="ListFadePoints"/>, so the last card ends whole. The soft mask is written only when its whole
        /// number changes, which a scroll does over its last few points alone.
        /// </summary>
        void ApplyFade(float scrolled)
        {
            var left = _scroll.vertical ? Mathf.Max(0f, _content.sizeDelta.y - _viewport.rect.height - scrolled) : 0f;
            _listFadeNow = Mathf.Min(_listFade, left);
            // A rect mask fades over half its softness.
            var softness = Mathf.RoundToInt(_listFadeNow * 2f);
            if (softness == _listSoftness)
                return;
            _listSoftness = softness;
            _listMask.softness = new Vector2Int(0, softness);
        }

        /// <summary>The ramps of the player's warehouse in the city, as the backend counts them; empty when the row carries none.</summary>
        static string RampsCopy(MapWarehouseSnapshot snapshot, string cityId, System.Globalization.CultureInfo culture)
        {
            if (snapshot.Items == null)
                return "";
            for (var i = 0; i < snapshot.Items.Length; i++)
            {
                var item = snapshot.Items[i];
                if (item.Owned && item.HasLoadingDocks && MapCities.Same(item.CityId, cityId))
                    return MapDispatchCopy.Format(Line(OpsContent.CityWarehouseRamps), item.LoadingDocks.ToString(culture), culture);
            }

            return "";
        }

        /// <summary>The player's trucks and drivers (the fleet read's rows, counted as they are); nothing while the fleet is not loaded.</summary>
        void FleetCopy(System.Globalization.CultureInfo culture)
        {
            var fleet = MapDispatch.Fleet;
            if (fleet.Status != MapFleetStatus.Ready || fleet.Assets == null)
                return;
            var trucks = 0;
            var drivers = 0;
            for (var i = 0; i < fleet.Assets.Length; i++)
            {
                if (fleet.Assets[i].Kind == MapFleetKind.Truck)
                    trucks++;
                else if (fleet.Assets[i].Kind == MapFleetKind.Driver)
                    drivers++;
            }

            _truckFull = trucks.ToString(culture);
            _driverFull = drivers.ToString(culture);
        }

        /// <summary>A card's second line: the cargo's name and its weight ("Textiles · 18 t"), each only when the backend sent it.</summary>
        static string CargoCopy(MapCityOffer offer, System.Globalization.CultureInfo culture, out string name, out string weight)
        {
            name = string.IsNullOrEmpty(offer.CargoId) ? "" : Line(MapCargoCopy.NameKey(offer.CargoId));
            if (!MapCargoCopy.TryWeight(offer.Quantity, offer.Unit, culture, out weight))
                weight = string.IsNullOrEmpty(offer.Quantity) ? "" : (offer.Quantity + " " + offer.Unit).Trim();
            return MapDispatchCopy.Join(name, weight);
        }

        /// <summary>The unfitted copy back on the labels (Layout fits it to the current width).</summary>
        void ApplyFullText()
        {
            _fitted = false;
            _plate.text = _plateOnly;
            _region.text = _regionOnly;
            _warehouse.text = _warehouseFull;
            _ramps.text = _rampsFull;
            _typical.text = _typicalFull;
            _truckCount.text = _truckFull;
            _driverCount.text = _driverFull;
            _offersTitle.text = _offersTitleFull;
            _count.text = _countFull;
            _empty.text = _emptyFull;
            _more.text = _moreFull;
            _bonus.text = _bonusFull;
            _demoMark.text = _demoMarkFull;
            if (_demoLabel != null)
                _demoLabel.text = _demoLabelFull;
            if (_goLabel != null)
                _goLabel.text = _goFull;
            if (_allJobsLabel != null)
                _allJobsLabel.text = _allJobsFull;
            for (var i = 0; i < MaxOfferRows; i++)
            {
                _rowOrigin[i].text = _originFull;
                _rowTitle[i].text = _rowTitleFull[i] ?? "";
                _rowMeta[i].text = _rowMetaFull[i] ?? "";
                _rowRewardLabel[i].text = _rowReward[i] ?? "";
                _rowDuration[i].text = _rowDurationFull[i] ?? "";
            }
        }

        /// <summary>
        /// The bonus badge: the backend's pinned warehouse bonus of the offers leaving the city, as one percentage or
        /// the lowest–highest when they differ (cold jobs without a cold room get less). Empty when no offer carries
        /// one. <paramref name="share"/> is the percentage alone, for a row too narrow for the whole badge.
        /// Display only: the value is the settlement's <c>warehouseBonusBps</c>, nothing is computed.
        /// </summary>
        static string BonusCopy(List<MapCityOffer> offers, System.Globalization.CultureInfo culture, out string share, out bool fromBackend)
        {
            fromBackend = false;
            share = "";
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
                return "";
            fromBackend = true;
            share = Share(high, culture);
            if (low < high)
                share = Share(low, culture) + "–" + share;
            return MapDispatchCopy.Format(Line(OpsContent.CityWarehouseBonusBadge), share, culture);
        }

        static string Share(int bps, System.Globalization.CultureInfo culture)
        {
            bps = Mathf.Min(bps, 100000);
            return LocalizedFormatting.SignedPercent(bps / 10000.0, culture, bps % 100 == 0 ? 0 : 1);
        }

        /// <summary>
        /// A tap on a card: the card becomes the selected one and its route is previewed on the map. The primary
        /// button opens it (<see cref="TapGo"/>).
        /// </summary>
        public bool TapOffer(int index)
        {
            if (index < 0 || index >= _rowCount || string.IsNullOrEmpty(_rowIds[index]))
                return false;
            if (_rowIds[index] != _selectedId)
            {
                _selectedId = _rowIds[index];
                PaintSelection();
                PreviewSelected();
            }

            return true;
        }

        /// <summary>The primary button: opens the selected job. False when no card is selected.</summary>
        public bool TapGo()
        {
            if (_levelGated)
                return false;
            if (_locked)
                return MapCityUnlockDialog.Open(transform, _cityId) != null;
            if (string.IsNullOrEmpty(_selectedId) || SelectedIndex < 0)
                return false;
            _openOffer?.Invoke(_selectedId);
            return true;
        }

        /// <summary>The "All jobs" link: the Jobs panel.</summary>
        public bool TapAllJobs()
        {
            if (_openJobs == null)
                return false;
            _openJobs.Invoke();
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

        /// <summary>The selected card's route options on the map, the picked one marked; nothing when no card is selected.</summary>
        void PreviewSelected()
        {
            if (!gameObject.activeSelf)
                return;
            var jobs = MapDispatch.Jobs;
            if (_selectedId.Length > 0 && jobs.Status == MapJobsStatus.Ready && jobs.Items != null)
            {
                for (var i = 0; i < jobs.Items.Length; i++)
                {
                    var item = jobs.Items[i];
                    if (item.ContractId != _selectedId || item.RouteOptions == null || item.RouteOptions.Length == 0)
                        continue;
                    MapRoutePreview.Show(PreviewPrefix + _selectedId, item.RouteOptions, MapDispatch.ChosenIndex(item));
                    return;
                }
            }

            if (MapRoutePreview.Key.StartsWith(PreviewPrefix, StringComparison.Ordinal))
                MapRoutePreview.Clear();
        }

        void PaintSelection()
        {
            for (var i = 0; i < MaxOfferRows; i++)
            {
                var on = i < _rowCount && _rowIds[i] == _selectedId && _selectedId.Length > 0;
                if (_rowFill[i] != null)
                    _rowFill[i].color = on ? SelectedCard : MapHudPalette.CardGlass;
                if (_rowSelected[i] != null)
                    _rowSelected[i].enabled = on;
                if (_rowLine[i] != null)
                    _rowLine[i].enabled = !on;
            }
        }

        /// <summary>The shell says where the badges start on the header's line, right of the city name: canvas units from the glass panel's left edge.</summary>
        internal void SetBadgeStart(float x)
        {
            _badgeStart = x;
        }

        /// <summary>
        /// Fills the glass panel below <paramref name="top"/> (the header: the city name and its badges),
        /// <paramref name="left"/> and <paramref name="right"/> inside its sides; canvas units. <paramref name="touch"/>
        /// is 44 points in canvas units, which gives the size of a point. The two font arguments are not used any
        /// more: every size comes from the type scale.
        /// </summary>
        public void Layout(float top, float left, float right, int font, int title, float touch)
        {
            var u = Mathf.Max(0.01f, touch / UiMetrics.MinTouch);
            var rect = (RectTransform)transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, BottomPadPoints * u);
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
            // This layout fits the copy as drawn now: the next frame need not lay it out again unless the font atlas
            // is rebuilt while it measures (OnFontRebuilt sets it again).
            _refitDue = false;
            BuildButtons(u);
            ApplyFullText();
            var width = Mathf.Max(1f, rect.rect.width);
            var height = Mathf.Max(1f, rect.rect.height);
            _laidOutWidth = width;
            var gap = UiMetrics.GapCards * u;
            var min = Mathf.Max(1, Mathf.RoundToInt(UiType.MinPoints * u));

            LayoutBadges(top, left, width, u, min);
            // A region with no room beside a long name stands on the locked city's line instead of going.
            if (_goldOffered && _warehouseState != MapCityWarehouse.Owned)
                _warehouse.text = _warehouseFull = _regionBadge.gameObject.activeSelf ? Line(OpsContent.CityLockedPlain) : MapDispatchCopy.Join(Line(OpsContent.CityLockedPlain), _regionOnly);

            // What the open panel must show under the header, measured before anything is placed: the warehouse
            // row (with the typical cargo line under it), the footer, and in the list the first two cards whole with
            // the top of the next one. The jobs title goes first when a short screen has no room for that, then the
            // banner is drawn smaller.
            var depotRow = MeasureDepot(u);
            var typical = MeasureTypical(width, u, min);
            var typicalTop = depotRow > 0f && typical > 0f ? depotRow + TypicalGapPoints * u : depotRow;
            var depot = typicalTop + typical;
            var footer = _goldOffered ? GoldFooterPoints(_packFull.Length > 0) * u
                : _rowCount > 0 || _locked ? UiMetrics.PrimaryHeight * u : _demoShown ? UiMetrics.SecondaryHeight * u : 0f;
            var listBottom = height - (footer > 0f ? footer + gap : 0f);
            var titleRow = UiType.Section.LineHeight(u);
            var card = UiMetrics.CardHeight * u;
            var whole = Mathf.Min(_rowCount, OpenWholeCards);
            var cards = whole > 0 ? whole * card + (whole - 1) * gap : 0f;
            var peeks = _rowCount > whole && whole > 0;
            var need = cards + (peeks ? gap + OpenPeekPoints * u : 0f);
            var needLeast = cards + (peeks ? gap + OpenPeekMinPoints * u : 0f);
            if (_goldOffered && whole == 0)
            {
                // The two prices take more of the panel's foot: the jobs title with its link and the line under it stay in
                // sight above them, and the banner gives the room.
                Type(_empty, UiType.Secondary, u, TextAnchor.UpperLeft);
                Box(_empty.rectTransform, 0f, 0f, width, UiType.Secondary.LineHeight(u));
                needLeast = need = titleRow + gap + Mathf.Max(UiType.Secondary.LineHeight(u), MapTextFit.Words(_empty, _emptyFull, _empty.fontSize, min)) + UiMetrics.GapIcon * u;
            }

            var wholeBanner = width / BannerAspect;
            var banner = wholeBanner;
            // The cards come first: where they leave no room for the whole banner and the line too (a phone), the
            // banner takes its smallest size and the typical cargo stands beside it, in the room it leaves.
            _typicalBeside = typical > 0f && (whole > 0 || _goldOffered)
                && listBottom - (wholeBanner + gap + depot + gap) < needLeast
                && FitTypicalSide(wholeBanner * BannerMinShare, width, u, min);
            if (_typicalBeside)
            {
                _typical.gameObject.SetActive(false);
                banner = wholeBanner * BannerMinShare;
                typical = 0f;
                typicalTop = depotRow;
                depot = depotRow;
            }

            // No warehouse row (the read has not arrived): its gap goes too, and the banner takes the room.
            var depotGap = depot > 0f ? gap : 0f;
            var room = listBottom - (banner + gap + depot + depotGap);
            _titleShown = _offersTitleFull.Length > 0 && (_goldOffered && whole == 0 || room - titleRow - gap >= need);
            var fixedRows = _titleShown && !(_goldOffered && whole == 0) ? titleRow + gap : 0f;
            _bannerShare = banner / wholeBanner;
            if (room - fixedRows < needLeast)
            {
                // A short screen: the next card shows less of its top first, then the banner is drawn smaller,
                // still whole.
                _bannerShare = Mathf.Clamp((banner - (needLeast - (room - fixedRows))) / wholeBanner, BannerMinShare, 1f);
                banner = wholeBanner * _bannerShare;
            }

            // A banner narrower than the panel sits in a thin glass frame, like a card; the picture keeps its own
            // shape inside it, so the frame is a little narrower than the room it was given.
            // Over the two prices the picture keeps the panel's width and gives a little of its height, cut round its middle.
            var cropped = _goldOffered && whole == 0 && !_typicalBeside && _bannerShare < 0.995f;
            _bannerFrame = _bannerShare < 0.995f && !cropped ? BannerFramePoints * u : 0f;
            _bodyWidth = width;
            _layoutGap = gap;
            _depotGap = depotGap;
            _depotHeight = depot;
            _bannerOpen = banner;
            _bannerOpenWidth = _bannerFrame > 0f
                ? (banner - _bannerFrame * 2f) * BannerAspect + _bannerFrame * 2f
                : cropped ? width : banner * BannerAspect;
            _bannerStrip = Mathf.Min(banner, BannerStripPoints * u);
            _openList = Mathf.Max(0f, listBottom - (banner + gap + depot + depotGap));
            LayoutBanner(u);
            _typicalSide.gameObject.SetActive(_typicalBeside);
            LayoutDepot(width, depotRow, u, min);
            Box(_typical.rectTransform, 0f, typicalTop, width, typical);
            _depot.gameObject.SetActive(depot > 0f);

            // The list's window is as high as it gets, under the folded banner. Its content starts with the room
            // the folding gives back, so the cards of an unscrolled list sit under the whole banner.
            var listTop = _bannerStrip + gap + depot + depotGap;
            Box(_viewport, 0f, listTop, width, Mathf.Max(0f, listBottom - listTop));
            // The soft mask softens both its edges. Its upper one is lifted clear of the window, where the hard mask
            // cuts it away, so only the edge above the "Go" button fades.
            _listFade = ListFadePoints * u;
            var lift = -(_listFade + 4f);
            if (!Mathf.Approximately(_listMask.padding.w, lift))
                _listMask.padding = new Vector4(0f, 0f, 0f, lift);
            LayoutList(width, _bannerOpen - _bannerStrip, u, min);
            LayoutFooter(width, height, u);
            PaintSelection();
            _appliedScroll = -1f;
            ApplyScroll();
            _fitted = true;
        }

        /// <summary>
        /// The plate and the region badges on the header's line, right of the city name. The region goes when it has
        /// no room, and then the plate (never cut).
        /// </summary>
        void LayoutBadges(float top, float left, float width, float u, int min)
        {
            var badge = UiMetrics.BadgeHeight * u;
            var y = -top + HeadTopPoints * u + (HeadNamePoints * u - badge) * 0.5f;
            var x = (_badgeStart >= 0f ? _badgeStart : left) - left;
            var right = width - CloseRoomPoints * u;
            var pad = 6f * u;
            Type(_plate, UiType.BadgeStrong, u, TextAnchor.MiddleCenter);
            Type(_region, UiType.Badge, u, TextAnchor.MiddleCenter);
            var plateWidth = MapTextFit.Width(_plate, _plateOnly) + pad * 2f;
            var plateOn = _plateOnly.Length > 0 && x + plateWidth <= right + 0.5f;
            _plateBadge.gameObject.SetActive(plateOn);
            if (plateOn)
            {
                Box(_plateBadge.rectTransform, x, y, plateWidth, badge);
                UiShapes.Round(_plateBadge, UiShapes.Fill(), UiMetrics.RadiusBadge * u);
                x += plateWidth + 5f * u;
            }

            var regionOn = _regionOnly.Length > 0;
            if (regionOn)
            {
                Fit(_region, _regionOnly, _region.fontSize, min, right - x - pad * 2f);
                regionOn = MapTextFit.Width(_region, _regionOnly) <= right - x - pad * 2f + 0.5f;
            }

            _regionBadge.gameObject.SetActive(regionOn);
            if (regionOn)
            {
                Box(_regionBadge.rectTransform, x, y, MapTextFit.Width(_region, _regionOnly) + pad * 2f, badge);
                UiShapes.Round(_regionBadge, UiShapes.Fill(), UiMetrics.RadiusBadge * u);
            }
        }

        /// <summary>The banner slot's shape and what is in it; <see cref="ApplyScroll"/> gives it its size.</summary>
        void LayoutBanner(float u)
        {
            // In its frame the picture's corners follow the frame's, one frame's width inside them.
            var framed = _bannerFrame > 0f;
            var radius = UiMetrics.RadiusCard - (framed ? BannerFramePoints : 0f);
            _frameCard.gameObject.SetActive(framed);
            _frameCardLine.gameObject.SetActive(framed);
            UiShapes.Round(_frameCard, UiShapes.Fill(), UiMetrics.RadiusCard * u);
            UiShapes.Round(_frameCardLine, UiShapes.Line(UiMetrics.RadiusCard, UiMetrics.LineWidth), UiMetrics.RadiusCard * u);
            _frameCardLine.fillCenter = false;
            UiShapes.Round(_frame, UiShapes.Fill(), radius * u);
            UiShapes.Round(_frameLine, UiShapes.Line(radius, UiMetrics.LineWidth), radius * u);
            _frameLine.fillCenter = false;
            var bannerRect = _banner.rectTransform;
            bannerRect.anchorMin = Vector2.zero;
            bannerRect.anchorMax = Vector2.one;
            bannerRect.offsetMin = Vector2.zero;
            bannerRect.offsetMax = Vector2.zero;
            var iconRect = _icon.rectTransform;
            iconRect.anchorMin = new Vector2(0.5f, 0.5f);
            iconRect.anchorMax = new Vector2(0.5f, 0.5f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.anchoredPosition = Vector2.zero;
        }

        /// <summary>
        /// The warehouse row's height: 22 pt in the warehouse city, else one quiet line (a badge high when the offers
        /// carry a bonus); nothing while the warehouse read has not arrived and there is no bonus to show.
        /// </summary>
        float MeasureDepot(float u)
        {
            if (_warehouseState == MapCityWarehouse.Owned)
                return DepotRowPoints * u;
            if (_bonusFull.Length > 0)
                return UiMetrics.BadgeHeight * u;
            return LevelOnRow ? UiMetrics.BadgeHeight * u : _warehouseFull.Length > 0 ? UiType.Secondary.LineHeight(u) : 0f;
        }

        /// <summary>
        /// The line with the city's typical cargo: its height, or nothing without the backend's cargo. Never cut:
        /// where the whole line has no room the lead word goes and the two names stay; a panel too narrow for the
        /// names on one line (a 4:3 tablet) wraps the whole line at a word.
        /// </summary>
        float MeasureTypical(float width, float u, int min)
        {
            Type(_typical, CardMeta, u, TextAnchor.MiddleLeft);
            var text = _typicalFull;
            _typical.gameObject.SetActive(text.Length > 0);
            if (text.Length == 0)
                return 0f;
            var line = CardMeta.LineHeight(u);
            if (MapTextFit.Width(_typical, text) > width)
            {
                var names = MapDispatchCopy.Join(_typicalDry, _typicalCold);
                if (MapTextFit.Width(_typical, names) <= width)
                {
                    text = names;
                }
                else
                {
                    Box(_typical.rectTransform, 0f, 0f, width, line);
                    line = Mathf.Max(line, MapTextFit.Words(_typical, text, _typical.fontSize, min));
                    _typical.verticalOverflow = VerticalWrapMode.Overflow;
                }
            }

            _typical.text = text;
            return line;
        }

        /// <summary>
        /// A phone's typical cargo beside a banner <paramref name="banner"/> high: "Known for" over the two names,
        /// wrapped at words, in the middle of the banner's height. False when it cannot stand there whole.
        /// </summary>
        bool FitTypicalSide(float banner, float width, float u, int min)
        {
            var frame = BannerFramePoints * u;
            var x = (banner - frame * 2f) * BannerAspect + frame * 2f + TypicalSideGapPoints * u;
            var room = width - x;
            if (room < TypicalSideMinPoints * u)
                return false;
            Type(_typicalSideTitle, UiType.Label, u, TextAnchor.MiddleLeft);
            Type(_typicalSideNames, CardMeta, u, TextAnchor.UpperLeft);
            var title = UiType.Label.LineHeight(u);
            Box(_typicalSideTitle.rectTransform, 0f, 0f, room, title);
            _typicalSideTitle.text = _typicalTitleFull;
            Box(_typicalSideNames.rectTransform, 0f, title, room, banner);
            var both = _typicalDry + "\n" + _typicalCold;
            var names = MapTextFit.Words(_typicalSideNames, both, _typicalSideNames.fontSize, min);
            _typicalSideNames.verticalOverflow = VerticalWrapMode.Overflow;
            var height = title + names;
            Box(_typicalSideNames.rectTransform, 0f, title, room, names);
            _typicalSideHeight = height;
            Box(_typicalSide, x, (banner - height) * 0.5f, room, height);
            return height <= banner + 0.5f && _typicalSideNames.text == both && MapTextFit.WordsFit(_typicalSideNames)
                && MapTextFit.Width(_typicalSideTitle, _typicalTitleFull) <= room + 0.5f;
        }

        /// <summary>
        /// The warehouse row, one line. In the warehouse city: the well with the warehouse icon, "Your warehouse",
        /// the ramps, the bonus badge when the offers carry the backend's percentage, and the fleet totals at the
        /// right; else one quiet line (and the badge). A row too narrow for all of it shows the badge as the
        /// percentage alone, then leaves the ramps out; nothing is cut.
        /// </summary>
        void LayoutDepot(float width, float line, float u, int min)
        {
            var gated = LevelOnRow;
            if (!gated)
                _warehouseTag.Hide();
            var owned = _warehouseState == MapCityWarehouse.Owned;
            var space = 6f * u;
            _warehouseWell.gameObject.SetActive(owned);
            var x = 0f;
            var right = width;
            if (owned)
            {
                var well = WellPoints * u;
                Box(_warehouseWell.rectTransform, 0f, (line - well) * 0.5f, well, well);
                UiShapes.Round(_warehouseWell, UiShapes.Fill(), 6f * u);
                var icon = WellIconPoints * u;
                var iconRect = _warehouseIcon.rectTransform;
                iconRect.anchorMin = new Vector2(0.5f, 0.5f);
                iconRect.anchorMax = new Vector2(0.5f, 0.5f);
                iconRect.pivot = new Vector2(0.5f, 0.5f);
                iconRect.sizeDelta = new Vector2(icon, icon);
                iconRect.anchoredPosition = Vector2.zero;
                x = well + space;

                // The fleet totals at the right: truck icon and count, driver icon and count.
                right = PlaceCount(_driverIcon, _driverCount, _driverFull, right, line, u);
                right = PlaceCount(_truckIcon, _truckCount, _truckFull, right, line, u);
            }
            else
            {
                _truckIcon.gameObject.SetActive(false);
                _truckCount.gameObject.SetActive(false);
                _driverIcon.gameObject.SetActive(false);
                _driverCount.gameObject.SetActive(false);
            }

            Type(_warehouse, owned ? DepotName : UiType.Secondary, u, TextAnchor.MiddleLeft);
            if (_warehouseState == MapCityWarehouse.Unknown)
                _warehouse.color = MapHudPalette.InkMuted;
            if (gated)
                Type(_warehouse, UiLevelTag.Style, u, TextAnchor.MiddleLeft);
            Type(_ramps, UiType.Label, u, TextAnchor.MiddleLeft);
            Type(_bonus, BonusBadge, u, TextAnchor.MiddleCenter);
            var pad = 6f * u;
            var room = right - x;
            var plate = gated ? UiLevelTag.Extra(u) : 0f;
            var name = _warehouseFull.Length > 0 ? MapTextFit.Width(_warehouse, _warehouseFull) + 1f + plate : 0f;
            var ramps = owned && _rampsFull.Length > 0 ? MapTextFit.Width(_ramps, _rampsFull) + 1f : 0f;
            var badgeText = _bonusFull;
            var badge = badgeText.Length > 0 ? MapTextFit.Width(_bonus, badgeText) + pad * 2f : 0f;
            if (badge > 0f && RowWidth(name, ramps, badge, space) > room)
            {
                badgeText = _bonusShort;
                badge = badgeText.Length > 0 ? MapTextFit.Width(_bonus, badgeText) + pad * 2f : 0f;
            }

            if (RowWidth(name, ramps, badge, space) > room)
                ramps = 0f;
            if (RowWidth(name, ramps, badge, space) > room)
            {
                // The name steps down before the badge goes.
                Fit(_warehouse, _warehouseFull, _warehouse.fontSize, min, room - plate - (badge > 0f ? badge + space : 0f));
                name = _warehouseFull.Length > 0 ? MapTextFit.Width(_warehouse, _warehouseFull) + 1f + plate : 0f;
                if (name > 0f && RowWidth(name, ramps, badge, space) > room)
                {
                    badge = 0f;
                    Fit(_warehouse, _warehouseFull, _warehouse.fontSize, min, room - plate);
                    name = Mathf.Min(room, MapTextFit.Width(_warehouse, _warehouseFull) + 1f + plate);
                }
            }

            _warehouse.gameObject.SetActive(_warehouseFull.Length > 0);
            if (gated)
                _warehouseTag.Place(_warehouseFull, x, 0f, line, name, u);
            else
                Box(_warehouse.rectTransform, x, 0f, name, line);
            x += name;
            _ramps.gameObject.SetActive(ramps > 0f);
            if (ramps > 0f)
            {
                Box(_ramps.rectTransform, x + space, 0f, ramps, line);
                x += space + ramps;
            }

            _bonusBadge.gameObject.SetActive(badge > 0f);
            if (badge > 0f)
            {
                _bonus.text = badgeText;
                var badgeHeight = UiMetrics.BadgeHeight * u;
                Box(_bonusBadge.rectTransform, x > 0f ? x + space : 0f, (line - badgeHeight) * 0.5f, badge, badgeHeight);
                UiShapes.Round(_bonusBadge, UiShapes.Fill(), UiMetrics.RadiusBadge * u);
                UiShapes.Round(_bonusLine, UiShapes.Line(UiMetrics.RadiusBadge, UiMetrics.LineWidth), UiMetrics.RadiusBadge * u);
                _bonusLine.fillCenter = false;
            }
        }

        static float RowWidth(float name, float ramps, float badge, float space)
        {
            return name + (ramps > 0f ? space + ramps : 0f) + (badge > 0f ? (name > 0f ? space : 0f) + badge : 0f);
        }

        /// <summary>An icon and its count ending at <paramref name="right"/> on the warehouse row; returns where the next thing to their left ends.</summary>
        float PlaceCount(Image icon, Text label, string text, float right, float line, float u)
        {
            var on = !string.IsNullOrEmpty(text);
            icon.gameObject.SetActive(on);
            label.gameObject.SetActive(on);
            if (!on)
                return right;
            Type(label, DepotCount, u, TextAnchor.MiddleLeft);
            var w = MapTextFit.Width(label, text) + 1f;
            var size = CountIconPoints * u;
            Box(label.rectTransform, right - w, 0f, w, line);
            Box(icon.rectTransform, right - w - 3f * u - size, (line - size) * 0.5f, size, size);
            return right - w - 3f * u - size - 6f * u;
        }

        /// <summary>
        /// The jobs title at the list's top, with their count in a pill and the "All jobs" link at the right; it
        /// scrolls away with the cards. Returns where the cards start.
        /// </summary>
        float LayoutTitle(float y, float width, float u, int min, float gap)
        {
            var on = _titleShown;
            _offersTitle.gameObject.SetActive(on);
            _countPill.gameObject.SetActive(on && _countFull.Length > 0);
            if (_allJobs != null)
                _allJobs.gameObject.SetActive(on && _allJobsFull.Length > 0);
            if (!on)
                return y;
            var line = UiType.Section.LineHeight(u);
            var right = width;
            if (_allJobs != null && _allJobs.gameObject.activeSelf)
            {
                var w = MapTextFit.Width(_allJobsLabel, _allJobsFull) + 2f;
                var linkLine = UiType.Link.LineHeight(u);
                Box((RectTransform)_allJobs.transform, width - w, y + (line - linkLine) * 0.5f, w, linkLine);
                _allJobs.GetComponent<UiButtonFace>().FitTouch();
                right = width - w - 8f * u;
            }

            Type(_offersTitle, UiType.Section, u, TextAnchor.MiddleLeft);
            Type(_count, Pill, u, TextAnchor.MiddleCenter);
            var pill = _countPill.gameObject.activeSelf ? Mathf.Max(16f * u, MapTextFit.Width(_count, _countFull) + 6f * u) : 0f;
            var titleRoom = right - (pill > 0f ? pill + 6f * u : 0f);
            Fit(_offersTitle, _offersTitleFull, _offersTitle.fontSize, min, titleRoom);
            if (MapTextFit.Width(_offersTitle, _offersTitleFull) > titleRoom + 0.5f && _allJobs != null && _allJobs.gameObject.activeSelf)
            {
                // The title before the link: the tab bar opens the same panel.
                _allJobs.gameObject.SetActive(false);
                titleRoom = width - (pill > 0f ? pill + 6f * u : 0f);
                Fit(_offersTitle, _offersTitleFull, UiType.Section.FontSize(u), min, titleRoom);
            }

            var titleWidth = Mathf.Min(titleRoom, MapTextFit.Width(_offersTitle, _offersTitleFull) + 1f);
            Box(_offersTitle.rectTransform, 0f, y, titleWidth, line);
            if (pill > 0f)
            {
                var pillHeight = PillPoints * u;
                Box(_countPill.rectTransform, titleWidth + 6f * u, y + (line - pillHeight) * 0.5f, pill, pillHeight);
                UiShapes.Round(_countPill, UiShapes.Fill(), pillHeight * 0.5f);
            }

            return y + line + gap;
        }

        /// <summary>
        /// The scrolling part, after <paramref name="lead"/> (the room the folded banner gives back): the jobs
        /// title, the cards, then "+N more" and the demo note; or the empty line.
        /// </summary>
        void LayoutList(float width, float lead, float u, int min)
        {
            var gap = UiMetrics.GapCards * u;
            var top = LayoutTitle(Mathf.Max(0f, lead), width, u, min, gap);
            // The origin shows on every card or on none: when one card has no room for it, all are laid out again
            // without it (every job here leaves the city in the panel's title).
            var y = LayoutCards(top, width, u, min, gap, true, out var originOnAll);
            if (!originOnAll)
                y = LayoutCards(top, width, u, min, gap, false, out originOnAll);

            // A line that is not shown takes no gap either, so a list that fits has nothing left to scroll to.
            y = Wrapped(_empty, _emptyFull, UiType.Secondary, u, min, y, y > top ? gap : 0f, width);
            y = Wrapped(_more, _moreFull, UiType.Label, u, min, y, y > top ? UiMetrics.GapIcon * u : 0f, width);
            var before = y;
            y = Wrapped(_demoMark, _demoMarkFull, UiType.Label, u, min, y, y > top ? gap : 0f, width);
            // Over the two prices there is room for the demo's note whole or not at all; the balance carries "Demo" too.
            if (_goldOffered && _rowCount == 0 && y > _viewport.rect.height + 1f)
                y = Wrapped(_demoMark, "", UiType.Label, u, min, before, 0f, width);
            _content.sizeDelta = new Vector2(0f, y);
            var scrolls = y > _viewport.rect.height + 1f;
            _scroll.vertical = scrolls;
            if (!scrolls)
                _content.anchoredPosition = Vector2.zero;
            else if (_content.anchoredPosition.y > y - _viewport.rect.height)
                _content.anchoredPosition = new Vector2(0f, y - _viewport.rect.height);
        }

        float LayoutCards(float top, float width, float u, int min, float gap, bool origin, out bool originOnAll)
        {
            var y = top;
            var shown = 0;
            _cardsBottom = 0f;
            originOnAll = true;
            for (var i = 0; i < MaxOfferRows; i++)
            {
                if (!_rows[i].gameObject.activeSelf)
                    continue;
                if (shown > 0)
                    y += gap;
                y += LayoutCard(i, y, width, u, min, origin);
                originOnAll &= _rowOrigin[i].gameObject.activeSelf;
                if (++shown <= CompactWholeCards)
                    _cardsBottom = y - top;
            }

            return y;
        }

        /// <summary>
        /// One card, 44 pt: "origin › destination" with the cold icon over cargo · weight at the left; the reward over
        /// the clock and the duration at the right. The reward and the duration are never cut. The destination is
        /// never cut either (fb13): the origin and its arrow go first (on every card together, when
        /// <paramref name="allowOrigin"/> is false), then the destination steps down to 12 pt.
        /// On the second line the weight is never cut: a cargo name too long for a narrow card ends with "…" before it.
        /// </summary>
        float LayoutCard(int i, float top, float width, float u, int min, bool allowOrigin)
        {
            var height = UiMetrics.CardHeight * u;
            var pad = CardPadPoints * u;
            Box((RectTransform)_rows[i].transform, 0f, top, width, height);
            var radius = UiMetrics.RadiusCard * u;
            UiShapes.Round(_rowFill[i], UiShapes.Fill(), radius);
            UiShapes.Round(_rowLine[i], UiShapes.Line(UiMetrics.RadiusCard, UiMetrics.LineWidth), radius);
            UiShapes.Round(_rowSelected[i], UiShapes.Line(UiMetrics.RadiusCard, UiMetrics.LineSelected), radius);
            _rowLine[i].fillCenter = false;
            _rowSelected[i].fillCenter = false;

            // The right column: the reward, and under it the clock and the duration.
            var reward = _rowRewardLabel[i];
            var rewardText = _rowReward[i] ?? "";
            Type(reward, UiType.Reward, u, TextAnchor.MiddleRight);
            Fit(reward, rewardText, reward.fontSize, min, (width - pad * 2f) * 0.6f);
            var rewardWidth = MapTextFit.Width(reward, rewardText) + 1f;
            var duration = _rowDuration[i];
            var durationText = _rowDurationFull[i] ?? "";
            var durationOn = durationText.Length > 0;
            duration.gameObject.SetActive(durationOn);
            _rowClock[i].gameObject.SetActive(durationOn);
            var clock = UiMetrics.IconInline * u;
            var durationWidth = 0f;
            if (durationOn)
            {
                Type(duration, UiType.Duration, u, TextAnchor.MiddleRight);
                Fit(duration, durationText, duration.fontSize, min, (width - pad * 2f) * 0.6f - clock - 3f * u);
                durationWidth = MapTextFit.Width(duration, durationText) + 1f;
            }

            var rewardLine = UiType.Reward.LineHeight(u);
            var durationLine = durationOn ? UiType.Duration.LineHeight(u) : 0f;
            var rightTop = (height - rewardLine - durationLine) * 0.5f;
            BoxRight(reward.rectTransform, pad, rightTop, rewardWidth, rewardLine);
            if (durationOn)
            {
                BoxRight(duration.rectTransform, pad, rightTop + rewardLine, durationWidth, durationLine);
                BoxRight(_rowClock[i].rectTransform, pad + durationWidth + 3f * u, rightTop + rewardLine + (durationLine - clock) * 0.5f, clock, clock);
            }

            var rightWidth = Mathf.Max(rewardWidth, durationOn ? durationWidth + 3f * u + clock : 0f);
            var room = Mathf.Max(1f, width - pad * 2f - CardGapPoints * u - rightWidth);

            // The left column, line 1: origin › destination and the cold icon.
            var title = _rowTitle[i];
            var titleText = _rowTitleFull[i] ?? "";
            var origin = _rowOrigin[i];
            var arrow = _rowArrow[i];
            Type(origin, UiType.CardTitle, u, TextAnchor.MiddleLeft);
            Type(arrow, UiType.CardTitle, u, TextAnchor.MiddleLeft);
            arrow.color = MapHudPalette.InkMuted;
            Type(title, UiType.CardTitleStrong, u, TextAnchor.MiddleLeft);
            var space = UiMetrics.GapIcon * u;
            var coldOn = _rowCold[i].gameObject.activeSelf;
            var cold = coldOn ? ColdPoints * u + space : 0f;
            var originWidth = MapTextFit.Width(origin, _originFull);
            var arrowWidth = MapTextFit.Width(arrow, arrow.text);
            var titleWidth = MapTextFit.Width(title, titleText);
            var originOn = allowOrigin && _originFull.Length > 0 && originWidth + space + arrowWidth + space + titleWidth + cold <= room;
            var arrowOn = originOn;
            if (!originOn)
            {
                Fit(title, titleText, title.fontSize, min, room - cold);
                titleWidth = MapTextFit.Width(title, titleText);
            }

            origin.gameObject.SetActive(originOn);
            arrow.gameObject.SetActive(arrowOn);
            var metaText = _rowMetaFull[i] ?? "";
            var metaOn = metaText.Length > 0;
            var titleLine = UiType.CardTitle.LineHeight(u);
            var metaLine = metaOn ? CardMeta.LineHeight(u) + u : 0f;
            var textTop = (height - titleLine - metaLine) * 0.5f;
            var x = pad;
            if (originOn)
            {
                Box(origin.rectTransform, x, textTop, originWidth + 1f, titleLine);
                x += originWidth + space;
            }

            if (arrowOn)
            {
                Box(arrow.rectTransform, x, textTop, arrowWidth + 1f, titleLine);
                x += arrowWidth + space;
            }

            Box(title.rectTransform, x, textTop, Mathf.Max(1f, titleWidth + 1f), titleLine);
            x += titleWidth + space;
            if (coldOn)
            {
                var size = ColdPoints * u;
                Box(_rowCold[i].rectTransform, x, textTop + (titleLine - size) * 0.5f, size, size);
            }

            // Line 2: cargo · weight.
            var meta = _rowMeta[i];
            meta.gameObject.SetActive(metaOn);
            if (metaOn)
            {
                // The label is as tall as the line's whole room, so it is never shorter than the text it draws.
                Type(meta, CardMeta, u, TextAnchor.MiddleLeft);
                Box(meta.rectTransform, pad, textTop + titleLine, room, metaLine);
                MapTextFit.Line(meta, metaText, meta.fontSize, min);
                meta.verticalOverflow = VerticalWrapMode.Overflow;
                var cargo = _rowCargo[i] ?? "";
                var weight = _rowWeight[i] ?? "";
                if (meta.text != metaText && cargo.Length > 0 && weight.Length > 0)
                {
                    // Too long for the card: the cargo's name gives way, the weight stays whole.
                    var tail = MapDispatchCopy.Separator + weight;
                    var name = MapManagementLayout.ClipLine(meta, cargo, room - MapTextFit.Width(meta, tail));
                    meta.text = name.Length > 1 ? name + tail : weight;
                }
            }

            return height;
        }

        /// <summary>The one primary button, or the route demo's button while there is no session; fixed at the panel's bottom.</summary>
        const float OpenTitlePoints = 18f;
        const float PackRowPoints = 38f;

        /// <summary>The locked city's foot with two prices: the title, the buttons and the pack row.</summary>
        static float GoldFooterPoints(bool pack)
        {
            return OpenTitlePoints + 4f + UiMetrics.PrimaryHeight + (pack ? UiMetrics.GapCards + PackRowPoints : 0f);
        }

        void LayoutGold(float width, float height, float u)
        {
            _openTitle.gameObject.SetActive(_goldOffered);
            _goGold.gameObject.SetActive(_goldOffered);
            var pack = _goldOffered && _packFull.Length > 0;
            _packRow.gameObject.SetActive(pack);
            if (!_goldOffered || !_levelGated)
                _openTitleTag.Hide();
            if (!_goldOffered)
                return;
            var min = Mathf.Max(1, Mathf.RoundToInt(UiType.MinPoints * u));
            var y = height - GoldFooterPoints(pack) * u;
            if (_levelGated)
            {
                _openTitleTag.Place(_openTitleFull, 0f, y, OpenTitlePoints * u, width, u);
            }
            else
            {
                Type(_openTitle, UiType.Section, u, TextAnchor.MiddleLeft);
                Box(_openTitle.rectTransform, 0f, y, width, OpenTitlePoints * u);
                MapTextFit.Line(_openTitle, _openTitleFull, _openTitle.fontSize, min);
                _openTitle.verticalOverflow = VerticalWrapMode.Overflow;
            }

            y += (OpenTitlePoints + 4f) * u;

            // Two prices of one weight: LGC amber, Gold on glass with its sign. The glass one is as high as the amber face.
            var gap = UiMetrics.GapCards * u;
            var half = (width - gap) * 0.5f;
            Box((RectTransform)_go.transform, 0f, y, half, UiMetrics.PrimaryHeight * u);
            _go.GetComponent<UiButtonFace>().FitTouch();
            // Below the level the LGC price is off and its face lies down on the edge: the Gold one goes down with it.
            var down = _levelGated ? UiMetrics.PrimaryHeight - UiMetrics.PrimaryFace : 0f;
            Box((RectTransform)_goGold.transform, half + gap, y + down * u, half, UiMetrics.PrimaryFace * u);
            _goGold.GetComponent<UiButtonFace>().FitTouch();
            MapTextFit.Line(_goLabel, _goFull, _goLabel.fontSize, min);
            var sign = 22f * u;
            _goGoldLabel.text = _goldFull;
            var text = Mathf.Min(half - sign - 20f * u, MapTextFit.Width(_goGoldLabel, _goldFull) + 1f);
            var start = (half - sign - 5f * u - text) * 0.5f;
            Box(_goGoldSign.rectTransform, start, (UiMetrics.PrimaryFace * u - sign) * 0.5f, sign, sign);
            Box(_goGoldLabel.rectTransform, start + sign + 5f * u, 0f, text, UiMetrics.PrimaryFace * u);
            MapTextFit.Line(_goGoldLabel, _goldFull, _goGoldLabel.fontSize, min);
            if (!pack)
                return;

            // The pack: a strip of its picture, "… in the Black Sea Line", and the arrow that says it opens.
            y += UiMetrics.PrimaryHeight * u + gap;
            Box((RectTransform)_packRow.transform, 0f, y, width, PackRowPoints * u);
            _packRow.GetComponent<UiButtonFace>().FitTouch();
            const float thumb = 58f;
            if (_packRowThumb != null && _packRowThumbId != _packId)
            {
                Discard(_packRowThumb.gameObject);
                _packRowThumb = null;
            }

            if (_packRowThumb == null)
                BuildPackThumb(thumb, u);
            Box(_packRowArrow.rectTransform, width - 20f * u, 0f, 12f * u, PackRowPoints * u);
            Box(_packRowLabel.rectTransform, (thumb + 9f) * u, 0f, width - (thumb + 9f + 24f) * u, PackRowPoints * u);
            MapTextFit.Words(_packRowLabel, _packFull, _packRowLabel.fontSize, min);
        }

        void BuildPackThumb(float thumb, float u)
        {
            _packRowThumbId = _packId;
            _packRowThumb = MapPackWidgets.Window(_packRow.GetComponent<UiButtonFace>().Face, "PackThumb", 1f, 1f, thumb, PackRowPoints - 2f, UiMetrics.RadiusCard - 1f, MapPackWidgets.Base, u);
            MapPackWidgets.Picture(_packRowThumb, "Picture", MapPackPictures.Region(_packId), 0f, 0f, thumb, PackRowPoints - 2f, 0.46f, 0.5f, u);
        }

        static void Discard(GameObject item)
        {
            item.SetActive(false);
            if (Application.isPlaying)
                Destroy(item);
            else
                DestroyImmediate(item);
        }

        void LayoutFooter(float width, float height, float u)
        {
            LayoutGold(width, height, u);
            var goOn = _rowCount > 0 || _locked;
            if (_go != null)
            {
                _go.gameObject.SetActive(goOn);
                if (goOn && !_goldOffered)
                {
                    var h = UiMetrics.PrimaryHeight * u;
                    Box((RectTransform)_go.transform, 0f, height - h, width, h);
                    _go.GetComponent<UiButtonFace>().FitTouch();
                }
            }

            if (_demo != null)
            {
                _demo.gameObject.SetActive(_demoShown);
                if (_demoShown && !goOn)
                {
                    var h = UiMetrics.SecondaryHeight * u;
                    Box((RectTransform)_demo.transform, 0f, height - h, width, h);
                    _demo.GetComponent<UiButtonFace>().FitTouch();
                }
            }
        }

        /// <summary>
        /// Wrapped text in the list, <paramref name="above"/> under <paramref name="y"/>, as tall as its lines, never
        /// broken inside a word. Returns the bottom; <paramref name="y"/> itself when there is no text.
        /// </summary>
        float Wrapped(Text label, string text, UiTextStyle style, float u, int min, float y, float above, float width)
        {
            var show = !string.IsNullOrEmpty(text);
            label.gameObject.SetActive(show);
            if (!show)
                return y;
            y += above;
            Type(label, style, u, TextAnchor.UpperLeft);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            Box(label.rectTransform, 0f, y, width, style.LineHeight(u));
            MapTextFit.Words(label, text, label.fontSize, min);
            label.verticalOverflow = VerticalWrapMode.Overflow;
            var h = Mathf.Max(style.LineHeight(u), TextHeight(label) + 2f);
            Box(label.rectTransform, 0f, y, width, h);
            return y + h;
        }

        /// <summary>fb14, kept for the old tests: true when a viewport this high was the old panel's short layout.</summary>
        internal static bool CompactPanel(float viewportHeight, float touch)
        {
            return viewportHeight > 1f && viewportHeight / MapJobsLayout.CanvasPerPoint(touch) < CompactMaxPoints;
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

        /// <summary>A label in a role of the type scale at <paramref name="u"/> units per point, on one line.</summary>
        static void Type(Text label, UiTextStyle style, float u, TextAnchor anchor)
        {
            label.font = UiFonts.For(style.SemiBold);
            label.fontStyle = FontStyle.Normal;
            label.fontSize = style.FontSize(u);
            label.color = style.Color;
            label.alignment = anchor;
            label.resizeTextForBestFit = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
        }

        /// <summary>A box <paramref name="x"/> from the parent's left and <paramref name="y"/> below its top.</summary>
        static void Box(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        /// <summary>A box whose right edge is <paramref name="right"/> inside the parent's right edge.</summary>
        static void BoxRight(RectTransform rect, float right, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-right, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        void Build()
        {
            var root = (RectTransform)transform;

            // The header's badges (they sit on the shell's label line, above this body).
            _plateBadge = Well(root, "PlateBadge");
            _plate = Label(_plateBadge.transform, "Plate", true);
            _regionBadge = Well(root, "RegionBadge");
            _region = Label(_regionBadge.transform, "Region", true);

            // The banner slot: a rounded plate that also masks the picture's corners, and a thin line over its edge.
            // Under it, the thin glass frame of a banner drawn narrower than the panel.
            _frameCard = UiGlass.Plate(root, "CityImageFrame", MapHudPalette.CardGlass, UiMetrics.RadiusCard, 1f, true);
            _frameCardLine = UiGlass.Outline(root, MapHudPalette.Line, UiMetrics.RadiusCard, UiMetrics.LineWidth, 1f);
            _frameCardLine.name = "CityImageFrameLine";
            _frameCardLine.fillCenter = false;
            _frame = OverlayWidgets.Image(root, "CityImage", MapHudPalette.Well, false, false);
            UiShapes.Round(_frame, UiShapes.Fill(), UiMetrics.RadiusCard);
            // A drag that starts on the picture scrolls the list too.
            _frame.raycastTarget = true;
            _frame.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            _placeholder = UiIcons.Get(UiIcons.City);
            _icon = OverlayWidgets.Icon(_frame.transform, "CityIcon", UiIcons.City, MapHudPalette.InkMuted);
            var banner = new GameObject("CityBanner", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            banner.hideFlags = HideFlags.DontSave;
            banner.transform.SetParent(_frame.transform, false);
            _banner = banner.GetComponent<RawImage>();
            _banner.raycastTarget = false;
            banner.SetActive(false);
            _frameLine = OverlayWidgets.Image(root, "CityImageLine", MapHudPalette.LineQuiet, false, false);
            UiShapes.Round(_frameLine, UiShapes.Line(UiMetrics.RadiusCard, UiMetrics.LineWidth), UiMetrics.RadiusCard);
            _frameLine.fillCenter = false;

            // The warehouse row: one line that follows under the banner as it folds.
            _depot = Host("CityDepot", root);
            _warehouseWell = Well(_depot, "WarehouseWell");
            _warehouseIcon = OverlayWidgets.Icon(_warehouseWell.transform, "WarehouseIcon", UiIcons.Warehouse, MapHudPalette.InkSecondary);
            _warehouse = Label(_depot, "Warehouse", false);
            _warehouseTag = UiLevelTag.For(_warehouse);
            _ramps = Label(_depot, "Ramps", false);
            _typical = Label(_depot, "TypicalCargo", false);
            _typicalSide = Host("TypicalCargoSide", root);
            _typicalSideGroup = _typicalSide.gameObject.AddComponent<CanvasGroup>();
            _typicalSideGroup.interactable = false;
            _typicalSideGroup.blocksRaycasts = false;
            _typicalSideTitle = Label(_typicalSide, "Title", false);
            _typicalSideNames = Label(_typicalSide, "Names", false);
            _typicalSide.gameObject.SetActive(false);
            _truckIcon = OverlayWidgets.Icon(_depot, "TruckIcon", UiIcons.Truck, MapHudPalette.InkSecondary);
            _truckCount = Label(_depot, "TruckCount", false);
            _driverIcon = OverlayWidgets.Icon(_depot, "DriverIcon", UiIcons.Staff, MapHudPalette.InkSecondary);
            _driverCount = Label(_depot, "DriverCount", false);
            _bonusBadge = OverlayWidgets.Image(_depot, "WarehouseBonusBadge", MapHudPalette.CyanFill, false, false);
            UiShapes.Round(_bonusBadge, UiShapes.Fill(), UiMetrics.RadiusBadge);
            _bonusLine = OverlayWidgets.Image(_bonusBadge.transform, "Line", MapHudPalette.CyanLine, false, false);
            UiShapes.Round(_bonusLine, UiShapes.Line(UiMetrics.RadiusBadge, UiMetrics.LineWidth), UiMetrics.RadiusBadge);
            _bonusLine.fillCenter = false;
            OverlayWidgets.Stretch(_bonusLine.rectTransform);
            _bonus = Label(_bonusBadge.transform, "WarehouseBonus", true);
            _openTitle = Label(root, "CityOpenTitle", false);
            _openTitleTag = UiLevelTag.For(_openTitle);
            _openTitle.gameObject.SetActive(false);

            // The list. Its window reaches up to where the banner folds to, so it lies under the banner and the
            // warehouse row of an unscrolled panel: it goes before them in the hierarchy.
            _viewport = Host("CityViewport", root);
            _viewport.SetSiblingIndex(_frameCard.transform.GetSiblingIndex());
            // Two masks: a hard one with the window's own edges (its picture is never drawn), and a soft one for the
            // fade above the "Go" button.
            var mask = _viewport.gameObject.AddComponent<Image>();
            mask.color = Color.white;
            mask.raycastTarget = true;
            _viewport.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            _listMask = _viewport.gameObject.AddComponent<RectMask2D>();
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
            _scroll.onValueChanged.AddListener(OnScrolled);

            // The jobs title row: the list's first row.
            _offersTitle = Label(_content, "OffersTitle", false);
            _countPill = Well(_content, "OffersCount");
            _count = Label(_countPill.transform, "Label", true);
            for (var i = 0; i < MaxOfferRows; i++)
            {
                var slot = i;
                var row = new GameObject("CityOffer" + i, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                row.hideFlags = HideFlags.DontSave;
                row.transform.SetParent(_content, false);
                // The card's own image only takes the touch; the glass under it is what shows.
                var hit = row.GetComponent<Image>();
                hit.color = OverlayWidgets.Clear;
                _rows[i] = row.GetComponent<Button>();
                _rows[i].transition = Selectable.Transition.None;
                _rows[i].targetGraphic = hit;
                _rows[i].onClick.AddListener(() => TapOffer(slot));
                _rowFill[i] = UiGlass.Plate(row.transform, "Fill", MapHudPalette.CardGlass, UiMetrics.RadiusCard, 1f, false);
                _rowLine[i] = UiGlass.Outline(row.transform, MapHudPalette.LineQuiet, UiMetrics.RadiusCard, UiMetrics.LineWidth, 1f);
                _rowLine[i].fillCenter = false;
                _rowSelected[i] = UiGlass.Outline(row.transform, MapHudPalette.Cyan, UiMetrics.RadiusCard, UiMetrics.LineSelected, 1f);
                _rowSelected[i].name = "Selected";
                _rowSelected[i].fillCenter = false;
                _rowSelected[i].enabled = false;
                _rowOrigin[i] = Label(row.transform, "Origin", false);
                _rowArrow[i] = Label(row.transform, "Arrow", false);
                _rowArrow[i].text = "›";
                _rowTitle[i] = Label(row.transform, "Title", false);
                _rowMeta[i] = Label(row.transform, "Meta", false);
                _rowRewardLabel[i] = Label(row.transform, "Reward", false);
                _rowClock[i] = OverlayWidgets.Icon(row.transform, "Clock", UiIcons.Duration, MapHudPalette.InkMuted);
                _rowDuration[i] = Label(row.transform, "Duration", false);
                _rowCold[i] = OverlayWidgets.Icon(row.transform, "Cold", UiIcons.ColdChain, MapHudPalette.Ice);
                _rowCold[i].gameObject.SetActive(false);
                // The old card's truck icon and route tag: not shown any more, kept until their tests are replaced.
                _rowIcon[i] = OverlayWidgets.Icon(row.transform, "Icon", UiIcons.Truck, MapHudPalette.InkMuted);
                _rowIcon[i].gameObject.SetActive(false);
                _rowTag[i] = OverlayWidgets.Image(row.transform, "Routes", MapHudPalette.Well, false, false);
                _rowTagLabel[i] = Label(_rowTag[i].transform, "Label", true);
                _rowTag[i].gameObject.SetActive(false);
                _rowIds[i] = "";
                _rowTitleFull[i] = "";
                _rowMetaFull[i] = "";
                row.SetActive(false);
            }

            _empty = Label(_content, "Empty", false);
            _more = Label(_content, "More", false);
            _demoMark = Label(_content, "DemoMark", false);
            BuildButtons(1f);
        }

        /// <summary>
        /// Below the city's level the button is the kit's disabled primary (muted glass, no edge or shadow, held
        /// down, not interactable); otherwise on. Akış-2 (1): the owner's Play at dac6e41 showed the bright orange
        /// button below the level: <see cref="BuildButtons"/> makes a fresh, enabled button when the layout's unit
        /// changes, after the paint had disabled the old one, so both call this.
        /// </summary>
        void ApplyGoState()
        {
            var goFace = _go != null ? _go.GetComponent<UiButtonFace>() : null;
            if (goFace == null)
                return;
            // The label says why; no second line under the button.
            if (_levelGated)
            {
                goFace.Disable(string.Empty);
                // "Opens at level 4" in the level's colour; a price that is off stays quiet.
                if (!_goldOffered)
                    goFace.Label.color = UiLevelTag.Style.Color;
            }
            else if (goFace.State == UiButtonState.Disabled)
                goFace.Enable();
        }

        /// <summary>
        /// The primary button, the "All jobs" link and the route demo's button, at <paramref name="u"/> units per
        /// point. The button kit takes its sizes when a button is made, so they are made again when the screen's
        /// scale changes (a resize; never during play on a phone).
        /// </summary>
        void BuildButtons(float u)
        {
            if (_go != null && Mathf.Abs(u - _builtUnit) <= 0.0005f)
                return;
            _builtUnit = u;
            Drop(_go);
            Drop(_allJobs);
            Drop(_demo);
            Drop(_goGold);
            Drop(_packRow);
            _packRowThumb = null;
            var root = (RectTransform)transform;
            _go = UiButtons.Primary(root, "CityGo", u);
            _goLabel = _go.GetComponent<UiButtonFace>().Label;
            _go.onClick.AddListener(() => TapGo());
            _go.gameObject.SetActive(false);
            ApplyGoState();
            _allJobs = UiButtons.Link(_content, "CityAllJobs", u);
            _allJobsLabel = _allJobs.GetComponent<UiButtonFace>().Label;
            _allJobs.onClick.AddListener(() => TapAllJobs());
            _allJobs.gameObject.SetActive(false);
            // Under the cards in the hierarchy, so a card wins where the link's 44 pt touch area reaches over it.
            _allJobs.transform.SetAsFirstSibling();
            _goGold = UiButtons.Secondary(root, "CityGoGold", u);
            _goGold.onClick.AddListener(() => TapGold());
            _goGoldLabel = _goGold.GetComponent<UiButtonFace>().Label;
            _goGoldSign = MapPackWidgets.Gold(_goGold.GetComponent<UiButtonFace>().Face, "GoldSign", 0f, 0f, 22f, u);
            _goGold.gameObject.SetActive(false);
            _packRow = UiButtons.Secondary(root, "CityPack", u);
            _packRow.onClick.AddListener(() => TapPack());
            _packRowLabel = _packRow.GetComponent<UiButtonFace>().Label;
            _packRowLabel.alignment = TextAnchor.MiddleLeft;
            _packRowLabel.fontSize = UiType.Secondary.FontSize(u);
            _packRowArrow = UiGlass.Label(_packRow.GetComponent<UiButtonFace>().Face, "Arrow", UiType.Link, u);
            _packRowArrow.alignment = TextAnchor.MiddleCenter;
            _packRowArrow.text = "\u203A";
            _packRow.gameObject.SetActive(false);
            _demo = UiButtons.Secondary(root, "CityRouteDemo", u);
            _demoLabel = _demo.GetComponent<UiButtonFace>().Label;
            _demo.onClick.AddListener(() => TapDemo());
            _demo.gameObject.SetActive(_demoShown);
        }

        static void Drop(Button button)
        {
            if (button == null)
                return;
            button.onClick.RemoveAllListeners();
            if (Application.isPlaying)
                Destroy(button.gameObject);
            else
                DestroyImmediate(button.gameObject);
        }

        void OnDestroy()
        {
            for (var i = 0; i < MaxOfferRows; i++)
            {
                if (_rows[i] != null)
                    _rows[i].onClick.RemoveAllListeners();
            }

            if (_go != null)
                _go.onClick.RemoveAllListeners();
            if (_allJobs != null)
                _allJobs.onClick.RemoveAllListeners();
            if (_demo != null)
                _demo.onClick.RemoveAllListeners();
            if (_scroll != null)
                _scroll.onValueChanged.RemoveListener(OnScrolled);
        }

        static Color Selected()
        {
            var color = new Color(0x28 / 255f, 0x46 / 255f, 0x5C / 255f, 1f);
            color.a = MapHudPalette.LinearAlpha(color, 0.78f, MapHudPalette.GlassTone);
            return color;
        }

        static RectTransform Host(string name, Transform parent)
        {
            var item = new GameObject(name, typeof(RectTransform));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            return (RectTransform)item.transform;
        }

        /// <summary>The dark rounded well behind a badge or an icon; takes no touches.</summary>
        static Image Well(Transform parent, string name)
        {
            var image = OverlayWidgets.Image(parent, name, MapHudPalette.Well, false, false);
            UiShapes.Round(image, UiShapes.Fill(), UiMetrics.RadiusBadge);
            return image;
        }

        /// <summary>One line of text; <paramref name="fill"/> stretches it over its parent (a badge's label).</summary>
        static Text Label(Transform parent, string name, bool fill)
        {
            var text = OverlayWidgets.Label(parent, name, UiFonts.Regular, FontStyle.Normal, MapHudPalette.Ink, TextAnchor.MiddleLeft);
            text.raycastTarget = false;
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            if (fill)
            {
                text.alignment = TextAnchor.MiddleCenter;
                OverlayWidgets.Stretch(text.rectTransform);
            }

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
            return label != null && label.gameObject.activeInHierarchy ? label.text : "";
        }

        static string Line(string key)
        {
            return string.IsNullOrEmpty(key) ? "" : MapDispatchCard.Resolve(key) ?? "";
        }
    }
}
