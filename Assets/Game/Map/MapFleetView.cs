using System.Collections.Generic;
using System.Globalization;
using LogistiCore.Backend;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// The Fleet (Filo) screen inside MapManagementPanel, in the visual identity's glass (step 8, approved 18 Dec:
    /// docs/design/ui-gorsel-cila/filo-magaza.md). The Fleet tab opens it wide: the title row carries the counters
    /// (trucks, drivers, idle) and "Buy"; under it the Trucks / Drivers / Trailers tabs and the list of that kind on
    /// the left, the selected asset on the right (its picture, status, driver or truck, trailer, route and arrival)
    /// with "Show on map". A narrow panel stacks the detail with a way back to the list.
    ///
    /// "Buy" opens the Shop page in the same panel (no tab of its own): one row per getMyAcquisitionOffers offer, with
    /// the price, the level and whether it can be bought exactly as the server sends them. A row that can be bought
    /// asks for confirmation; the confirmed tap is <see cref="MapShopPurchase"/>'s one command, and a small window shows
    /// the new truck's plate and driver once the server confirmed it.
    ///
    /// Data comes from <see cref="MapFleetStore"/>, <see cref="MapRoadDeliveryStore"/> and <see cref="MapShopStore"/>;
    /// only while there is no session (Unconfigured) does it show <see cref="MapFleetDemo"/> and
    /// <see cref="MapShopDemo"/>, marked as demo, without putting them in the stores. The screen is built again from
    /// its state on every change (not per frame).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapFleetView : MonoBehaviour
    {
        public const int MaxRows = 20;

        public enum Page { Fleet, Shop }
        public enum Tab { Trucks, Drivers, Trailers }

        const float TabsHeight = 32f;
        const float CardHeight = 48f;
        const float CardGap = 6f;
        const float DetailPad = 12f;
        const float FactRow = 21f;

        /// <summary>From the detail's top margin to its first fact: the name and the duty stand above.</summary>
        const float FactsTop = 60f;
        const float DetailPlateHeight = 28f;
        const float RoadLine = 3f;

        /// <summary>The words' share of the detail; its picture shows what matters right of them.</summary>
        const float WordsShare = 0.60f;
        const float WordsMin = 200f;

        const float RowInset = 4f;
        const float RowPicture = 68f;
        const float RowPlateHeight = 20f;

        /// <summary>A picture lower than this shows only its middle.</summary>
        const float SmallPicture = 80f;

        const float PlateRadius = 3.5f;
        const float PlateBand = 19f;
        static readonly Color PlateFace = new Color(0.95f, 0.96f, 0.97f, 1f);
        static readonly Color PlateStrip = new Color(0.06f, 0.24f, 0.62f, 1f);
        static readonly Color PlateInk = new Color(0.05f, 0.07f, 0.11f, 1f);

        const float ShopRowHeight = 64f;
        const float ShopButtonWidth = 168f;
        const float NarrowShopRow = 330f;
        const float ShopTextFloor = 12f;

        /// <summary>From this width the Shop's trucks and drivers are picture cards side by side.</summary>
        const float WideShop = 560f;
        const float OfferCardHeight = 208f;
        const float StateHeight = 150f;

        // Built again on every change.
        RectTransform _content;
        RectTransform _head;
        RectTransform _backdrop;
        RectTransform _list;
        RectTransform _listContent;
        RectTransform _detail;
        RectTransform _detailScroll;
        ScrollRect _detailScrollRect;
        Text _detailName;
        RawImage _scene;
        Rect _scenePart;
        string _sceneShown = "";
        string _sceneOf = "";
        float _sceneSince = -1f;
        RectTransform _roadDone;
        System.DateTime _roadStart;
        System.DateTime _roadEnd;
        readonly List<Counted> _counted = new List<Counted>(8);
        float _nextTick;
        FacilityEffectsSettings _effects;
        Button _focus;
        Text _focusLabel;
        Button _back;
        Text _backLabel;
        RectTransform _confirm;
        readonly List<string> _facts = new List<string>(8);
        readonly List<RectTransform> _rows = new List<RectTransform>(MaxRows);
        readonly List<Text> _rowTitle = new List<Text>(MaxRows);
        readonly List<Text> _rowMeta = new List<Text>(MaxRows);
        readonly List<string> _rowIds = new List<string>(MaxRows);
        readonly List<Button> _shopButtons = new List<Button>(4);

        Page _page = Page.Fleet;
        Tab _tab = Tab.Trucks;
        // The Shop's packs and Gold (25 Dec design round): the open pack window, the part shown (packs, Gold, trucks and
        // drivers; each a page of its own) and where it is scrolled to. Without packs in MapPackShopStore the Shop page
        // is the trucks and drivers alone.
        string _openPack = "";
        RectTransform _packWindow;
        MapPackDetail _packDetail;
        MapPackShelf _shelf;
        ScrollRect _shopScroll;
        float _shopScrolled;
        int _shopPart = TrucksPart;
        // Opened by Fleet's own "Buy": the Shop shows the way back there. From the Shop tab there is none.
        bool _shopFromFleet;
        readonly Image[] _partFill = new Image[3];
        readonly Text[] _partLabel = new Text[3];
        MapShopOffer _confirmOffer;
        bool _confirming;
        RectTransform _receipt;

        /// <summary>Where the window being drawn again stood on the canvas; below zero: none was open, a new one goes on top.</summary>
        int _windowPlace = -1;
        string _demoSelected = "";
        bool _demo;
        bool _detailPage;
        bool _expanded;
        bool _split;
        float _listFraction = MapJobsLayout.ListShare;
        float _pad;
        float _top;
        float _touch = 44f;
        float _scale = 1f;
        float _unit = 1f;
        float _bandLeft = -1f;
        float _bandRight;
        float _listScroll;
        string _listChosen = "";
        string _statusText = "";
        System.DateTime _demoArrival;
        bool _hasDemoArrival;
        MapFleetSnapshot _shown;
        BuildKey _builtFor;
        bool _hasBuilt;
        bool _dirty = true;

        public MapFleetStatus Status => MapFleetStore.Current.Status;

        /// <summary>The asset the screen shows as selected: the chosen one, else the first of the open tab.</summary>
        public string SelectedId => EffectiveSelection(CurrentFleet(out _));

        /// <summary>True while the screen shows the demo fleet (no session).</summary>
        public bool IsDemo { get { EnsureBuilt(); return _demo; } }

        public Page CurrentPage => _page;
        public Tab CurrentTab => _tab;

        /// <summary>The selected asset's duty as shown; Unknown when nothing is selected.</summary>
        public MapFleetDuty SelectedDuty
        {
            get
            {
                var fleet = CurrentFleet(out var demo);
                return fleet.TryGet(EffectiveSelection(fleet), out var asset) ? MapFleetDuties.Of(fleet, asset, CurrentRoad(demo)) : MapFleetDuty.Unknown;
            }
        }

        public string FollowText { get { EnsureBuilt(); return _focus != null && _focus.gameObject.activeInHierarchy ? _focusLabel.text : string.Empty; } }

        // Owner decision 3 (18 Dec): the held "Assign driver" and "Maintenance" buttons and their note are gone.
        public bool AssignVisible => false;
        public bool AssignInteractable => false;
        public bool MaintenanceVisible => false;
        public bool MaintenanceInteractable => false;
        public string AssignText => string.Empty;
        public string MaintenanceText => string.Empty;
        public string HoldText => string.Empty;

        public bool DetailPictureVisible { get { EnsureBuilt(); return _scene != null && _scene.gameObject.activeInHierarchy && _scene.texture != null; } }
        internal RectTransform FollowRect { get { EnsureBuilt(); return _focus != null ? (RectTransform)_focus.transform : null; } }
        internal RectTransform DetailScrollRect { get { EnsureBuilt(); return _detailScroll; } }
        public string StatusText { get { EnsureBuilt(); return _statusText ?? string.Empty; } }
        public string DetailName => DetailVisible && _detailName != null ? _detailName.text : string.Empty;

        /// <summary>The detail's facts as one text: the status, then "label: value" lines.</summary>
        public string DetailBody
        {
            get
            {
                if (!DetailVisible)
                    return string.Empty;
                return string.Join("\n", _facts);
            }
        }

        public bool FocusActive { get { EnsureBuilt(); return _focus != null && _focus.gameObject.activeInHierarchy && _focus.interactable; } }
        public bool DetailVisible { get { EnsureBuilt(); return _detail != null && _detail.gameObject.activeInHierarchy; } }
        public bool ListVisible { get { EnsureBuilt(); return _list != null && _list.gameObject.activeInHierarchy; } }

        /// <summary>Offers on the Shop page as shown (demo or read).</summary>
        public int ShopRowCount { get { EnsureBuilt(); return _page == Page.Shop ? _shopButtons.Count : 0; } }

        /// <summary>True while the purchase confirmation is open.</summary>
        public bool ConfirmOpen { get { EnsureBuilt(); return _confirm != null; } }

        public string RowId(int index)
        {
            EnsureBuilt();
            return index >= 0 && index < _rowIds.Count ? _rowIds[index] ?? "" : "";
        }

        public string RowTitle(int index)
        {
            EnsureBuilt();
            return index >= 0 && index < _rowTitle.Count && _rowTitle[index] != null ? _rowTitle[index].text ?? "" : "";
        }

        public string RowMetaText(int index)
        {
            EnsureBuilt();
            return index >= 0 && index < _rowMeta.Count && _rowMeta[index] != null ? _rowMeta[index].text ?? "" : "";
        }

        public int ActiveRowCount { get { EnsureBuilt(); return _rows.Count; } }

        /// <summary>The expanded panel is wide enough for the list and the detail side by side.</summary>
        internal bool SplitActive { get { EnsureBuilt(); return _split; } }

        /// <summary>The list and the detail are both shown, the list on the left of the detail.</summary>
        internal bool ListBesideDetail =>
            ListVisible && DetailVisible && _list.anchorMax.x < 1f && _list.anchorMax.x <= _detail.anchorMin.x + 0.0001f;

        internal float ListFractionShown { get { EnsureBuilt(); return _listFraction; } }
        internal bool BackVisible { get { EnsureBuilt(); return _back != null && _back.gameObject.activeInHierarchy; } }
        internal bool DetailScrollEnabled { get { EnsureBuilt(); return _detailScrollRect != null && _detailScrollRect.vertical; } }

        internal Rect BackHitPixels()
        {
            EnsureBuilt();
            return _back == null ? default : MapManagementLayout.HitRect(TouchArea(_back), PlacedScale());
        }

        /// <summary>True when the scrolling detail reaches under the "Show on map" button.</summary>
        internal bool DetailTextUnderFocus()
        {
            EnsureBuilt();
            if (!DetailVisible || _focus == null || !_focus.gameObject.activeInHierarchy)
                return false;
            var text = WorldRect(_detailScroll);
            var focus = WorldRect((RectTransform)_focus.transform);
            var x = Mathf.Min(text.xMax, focus.xMax) - Mathf.Max(text.xMin, focus.xMin);
            var y = Mathf.Min(text.yMax, focus.yMax) - Mathf.Max(text.yMin, focus.yMin);
            return x > 0.5f && y > 0.5f;
        }

        /// <summary>True when a card's name and its state line overlap.</summary>
        internal bool RowTitleOverlapsMeta(int index)
        {
            EnsureBuilt();
            if (index < 0 || index >= _rows.Count)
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
            view.Rebuild();
            return view;
        }

        void OnEnable()
        {
            MapFleetStateRead.Applied -= OnApplied;
            MapFleetStateRead.Applied += OnApplied;
            MapRoadDeliveriesRead.Applied -= OnApplied;
            MapRoadDeliveriesRead.Applied += OnApplied;
            MapAcquisitionOffersRead.Applied -= OnApplied;
            MapAcquisitionOffersRead.Applied += OnApplied;
            MapShopPurchase.Changed -= OnApplied;
            MapShopPurchase.Changed += OnApplied;
            MapPackShopStore.Changed -= OnApplied;
            MapPackShopStore.Changed += OnApplied;
            MapFleetStateRead.TryRefresh();
            Refresh();
        }

        void OnDisable()
        {
            MapFleetStateRead.Applied -= OnApplied;
            MapRoadDeliveriesRead.Applied -= OnApplied;
            MapAcquisitionOffersRead.Applied -= OnApplied;
            MapShopPurchase.Changed -= OnApplied;
            MapPackShopStore.Changed -= OnApplied;
            _confirming = false;
            _openPack = "";
            CloseConfirmWindow();
            // The panel shows another module next time: the Shop page and its title step back to the Fleet page.
            _page = Page.Fleet;
            var panel = GetComponentInParent<MapManagementPanel>();
            if (panel != null)
                panel.SetSwitchHidden(false);
        }

        void OnDestroy()
        {
            CloseConfirmWindow();
        }

        void OnApplied()
        {
            Refresh();
        }

        /// <summary>
        /// The fleet the screen shows: the store's, or the demo fleet while there is no session (Unconfigured). The
        /// demo never enters the store.
        /// </summary>
        MapFleetSnapshot CurrentFleet(out bool demo)
        {
            var store = MapFleetStore.Current;
            demo = store.Status == MapFleetStatus.Unconfigured;
            return demo ? MapFleetDemo.Fleet(_demoSelected) : store;
        }

        static MapRoadDeliverySnapshot CurrentRoad(bool demo)
        {
            return demo ? MapFleetDemo.Road() : MapRoadDeliveryStore.Current;
        }

        /// <summary>The offers the Shop page shows: the demo's without a session, else the store's.</summary>
        static MapShopSnapshot CurrentShop()
        {
            if (MapShopStore.HasOverride)
                return MapShopStore.Current;
            return MapFleetStore.Current.Status == MapFleetStatus.Unconfigured ? MapShopDemo.Shop() : MapShopStore.Current;
        }

        public void Refresh()
        {
            Rebuild();
        }

        /// <summary>Selects an asset: its tab opens and, on a narrow panel, its detail.</summary>
        public void Select(string assetId)
        {
            assetId = assetId ?? "";
            var fleet = CurrentFleet(out var demo);
            if (demo)
                _demoSelected = assetId;
            else
                MapFleetStore.Select(assetId);
            if (fleet.TryGet(assetId, out var asset))
                _tab = TabOf(asset.Kind);
            if (assetId.Length > 0)
                _detailPage = true;
            _page = Page.Fleet;
            Rebuild();
        }

        /// <summary>Opens a tab; its first asset is selected (the detail beside the list shows it).</summary>
        public void SetTab(Tab tab)
        {
            _tab = tab;
            _detailPage = false;
            _listScroll = 0f;
            var fleet = CurrentFleet(out var demo);
            var first = FirstOf(fleet, KindOf(tab));
            if (demo)
                _demoSelected = first;
            else
                MapFleetStore.Select(first);
            Rebuild();
        }

        public void ShowList()
        {
            _detailPage = false;
            Rebuild();
        }

        /// <summary>The Shop's parts, in the order of its title row.</summary>
        public const int PacksPart = 0;
        public const int GoldPart = 1;
        public const int TrucksPart = 2;

        /// <summary>
        /// "Buy": the Shop page in the same panel, at the trucks and drivers (owner, 25 Dec: who comes to buy a truck does
        /// not pass the packs first). Every opening reads the offers again.
        /// </summary>
        public void OpenShop()
        {
            OpenShop(TrucksPart);
            _shopFromFleet = true;
        }

        /// <summary>The Shop page is what this panel shows (the Shop tab is lit then, not Fleet's).</summary>
        public bool ShopOpen => _page == Page.Shop;

        public void OpenShop(int part)
        {
            _page = Page.Shop;
            _shopPart = part;
            _shopFromFleet = false;
            _confirming = false;
            _openPack = "";
            _shopScrolled = 0f;
            MapAcquisitionOffersRead.OpenShop();
            MapPackCheckout.ShopOpened();
            AppAnalytics.Events.ShopView(part == PacksPart ? "packs" : part == GoldPart ? "gold" : "trucks");
            Rebuild();
        }

        /// <summary>A pack card: its window, city by city, over the Shop.</summary>
        public void OpenPack(string packId)
        {
            if (!MapPackShopStore.Current.TryPack(packId, out _))
                return;
            _openPack = packId;
            AppAnalytics.Events.PackView(packId);
            Rebuild();
        }

        public void ClosePack()
        {
            _openPack = "";
            Rebuild();
        }

        internal MapPackDetail PackWindow { get { EnsureBuilt(); return _packDetail; } }
        internal MapPackShelf PackShelf { get { EnsureBuilt(); return _shelf; } }
        internal ScrollRect ShopScroll { get { EnsureBuilt(); return _shopScroll; } }

        internal int ShopPart => _shopPart;

        /// <summary>The parts of the Shop: packs, Gold, trucks and drivers. Each is a page of its own.</summary>
        public void ShowShopPart(int part)
        {
            if (_page != Page.Shop || part == _shopPart || part < PacksPart || part > TrucksPart)
                return;
            _shopPart = part;
            _shopScrolled = 0f;
            Rebuild();
        }

        /// <summary>"‹ Fleet": back from the Shop page.</summary>
        public void OpenFleet()
        {
            _page = Page.Fleet;
            _confirming = false;
            _openPack = "";
            Rebuild();
        }

        /// <summary>A row's Buy: asks for confirmation first (rule 1 of the purchase rules).</summary>
        public void AskToBuy(int index)
        {
            var offers = CurrentShop().Offers;
            if (index < 0 || index >= offers.Length || !offers[index].Eligible || MapShopPurchase.Busy)
                return;
            MapShopPurchase.ClearMessage();
            _confirmOffer = offers[index];
            _confirming = true;
            Rebuild();
        }

        /// <summary>
        /// The confirmation's Buy: one command. The window stays, its button busy, until the server's word is in.
        /// </summary>
        public void ConfirmPurchase()
        {
            if (_confirming && Buyable(_confirmOffer.OfferId, out var offer))
                AppAnalytics.Events.VehicleBuyIntent(offer.CommandKind, offer.Price, MapShopPurchase.TryBuy(offer));
            Rebuild();
        }

        /// <summary>The offer as the shop has it now, when it can still be bought.</summary>
        static bool Buyable(string offerId, out MapShopOffer offer)
        {
            var offers = CurrentShop().Offers;
            for (var i = 0; i < offers.Length; i++)
            {
                offer = offers[i];
                if (offer.OfferId == offerId)
                    return offer.Eligible;
            }

            offer = default;
            return false;
        }

        /// <summary>The celebration's main button: the open jobs, for the new truck.</summary>
        public void FindJob()
        {
            if (MapShopPurchase.TryReceipt(out var receipt))
                MapJobsEquipmentSelection.Prefer(receipt.TruckId, receipt.DriverId);
            MapShopPurchase.Dismiss();
            var shell = GetComponentInParent<MapCommandShell>();
            if (shell != null)
                shell.OpenJobs(MapJobCategory.Available);
        }

        /// <summary>The celebration's second button: the new truck (or driver) in the fleet list.</summary>
        public void ShowBought()
        {
            MapShopPurchase.TryReceipt(out var receipt);
            MapShopPurchase.Dismiss();
            OpenFleet();
            Select(receipt.WithTruck ? receipt.TruckId : receipt.DriverId);
        }

        public void CloseConfirm()
        {
            if (MapShopPurchase.Busy)
                return;
            _confirming = false;
            Rebuild();
        }

        /// <summary>
        /// "Show on map": centres the map on the selected asset (its reported position, else its city). The expanded
        /// Fleet screen first steps down to the compact panel so the map is in view.
        /// </summary>
        public bool TryFocusSelected()
        {
            var snapshot = CurrentFleet(out _);
            if (!snapshot.TryGet(EffectiveSelection(snapshot), out var asset))
                return false;

            var shell = GetComponentInParent<MapCommandShell>();
            var rig = shell != null ? FindRig(shell) : null;
            if (rig == null)
                return false;
            if (!asset.HasGps && !asset.HasKnownCity)
                return false;

            if (_expanded && shell != null)
                shell.SetManagementExpanded(false);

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
            EnsureBuilt();
            if (index < 0 || index >= _rows.Count)
                return default;
            return MapManagementLayout.HitRect(_rows[index], PlacedScale());
        }

        public Rect FocusHitPixels()
        {
            EnsureBuilt();
            return _focus == null ? default : MapManagementLayout.HitRect(TouchArea(_focus), PlacedScale());
        }

        float PlacedScale()
        {
            var panel = GetComponentInParent<MapManagementPanel>();
            return panel != null ? panel.PlacedCanvasScale : _scale;
        }

        /// <summary>
        /// The management panel's title row, in canvas units from the panel's left and right edges: the counters and
        /// "Buy" go between the title and the expand and close buttons. Without it (a bare view in tests) they take a
        /// row of their own at the top.
        /// </summary>
        internal void SetHeaderBand(float left, float right)
        {
            _bandLeft = left;
            _bandRight = right;
        }

        public void Place(float pad, float top, float font, float title, float touch, float scale, bool expanded)
        {
            _pad = pad;
            _top = top;
            _touch = touch > 0.0001f ? touch : 44f;
            _scale = scale < 0.0001f ? 1f : scale;
            _expanded = expanded;
            Rebuild();
        }

        // ---------------------------------------------------------------- Build

        /// <summary>
        /// Everything the screen is drawn from. Opening the panel places it several times in one frame (shown, placed,
        /// expanded); when nothing here changed the screen is not built again.
        /// </summary>
        readonly struct BuildKey : System.IEquatable<BuildKey>
        {
            readonly Page _page;
            readonly int _part;
            readonly Tab _tab;
            readonly string _confirm;
            readonly int _purchase;
            readonly bool _refreshing;
            readonly bool _detailPage;
            readonly bool _expanded;
            readonly Vector2 _size;
            readonly Vector4 _frame;
            readonly string _locale;
            readonly MapFleetStatus _fleetStatus;
            readonly object _fleetAssets;
            readonly string _selected;
            readonly object _road;
            readonly MapShopStatus _shopStatus;
            readonly object _offers;
            readonly bool _rateLimited;
            readonly string _pack;
            readonly int _packs;

            public BuildKey(MapFleetView view, MapFleetSnapshot fleet, bool demo, Vector2 size)
            {
                _page = view._page;
                _part = view._shopPart * 2 + (view._shopFromFleet ? 1 : 0);
                _tab = view._tab;
                _confirm = view._confirming ? view._confirmOffer.OfferId : "";
                _purchase = MapShopPurchase.Version;
                _refreshing = MapAcquisitionOffersRead.Refreshing;
                _detailPage = view._detailPage;
                _expanded = view._expanded;
                _size = size;
                _frame = new Vector4(view._pad, view._top, view._touch, view._bandLeft + view._bandRight * 7919f);
                _locale = LocaleService.CurrentCode ?? "";
                _fleetStatus = fleet.Status;
                // The demo is the same every time; a store snapshot is a new array whenever it changes.
                _fleetAssets = demo ? (object)typeof(MapFleetDemo) : fleet.Assets;
                _selected = fleet.SelectedId ?? "";
                _road = demo ? (object)typeof(MapFleetDemo) : MapRoadDeliveryStore.Current.Items;
                var shop = CurrentShop();
                _shopStatus = shop.Status;
                _offers = demo && !MapShopStore.HasOverride ? (object)typeof(MapShopDemo) : shop.Offers;
                _rateLimited = MapFleetStateRead.RateLimited || MapAcquisitionOffersRead.RateLimited;
                _pack = view._openPack;
                _packs = MapPackShopStore.Version;
            }

            public bool Equals(BuildKey other)
            {
                return _page == other._page && _part == other._part && _tab == other._tab && _confirm == other._confirm && _purchase == other._purchase && _refreshing == other._refreshing && _detailPage == other._detailPage
                    && _expanded == other._expanded && _size == other._size && _frame == other._frame && _locale == other._locale
                    && _fleetStatus == other._fleetStatus && ReferenceEquals(_fleetAssets, other._fleetAssets) && _selected == other._selected
                    && ReferenceEquals(_road, other._road) && _shopStatus == other._shopStatus && ReferenceEquals(_offers, other._offers)
                    && _rateLimited == other._rateLimited && _pack == other._pack && _packs == other._packs;
            }
        }

        /// <summary>
        /// Marks the screen for building. It is built once, at the end of the frame (several placements in one frame
        /// cost one build), or at once when something reads it.
        /// </summary>
        void Rebuild()
        {
            _dirty = true;
        }

        void LateUpdate()
        {
            if (_dirty)
                BuildNow();
            Settle();
            if (_counted.Count == 0 || Time.unscaledTime < _nextTick)
                return;
            _nextTick = Time.unscaledTime + 1f;
            Tick();
        }

        void EnsureBuilt()
        {
            if (_dirty)
                BuildNow();
        }

        void BuildNow()
        {
            _dirty = false;
            var root = (RectTransform)transform;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = new Vector2(_pad, _pad);
            root.offsetMax = new Vector2(-_pad, -_top);
            _unit = MapJobsLayout.CanvasPerPoint(_touch);

            // Also when nothing is built again: closing the screen showed the panel's own title, the Shop has one.
            var panel = GetComponentInParent<MapManagementPanel>();
            if (panel != null)
                panel.SetSwitchHidden(_page == Page.Shop);

            var current = CurrentFleet(out var isDemo);
            // Without a trailer there is no Trailers tab: whoever stands on it sees the trucks.
            if (_tab == Tab.Trailers && current.Status == MapFleetStatus.Ready && Count(current, MapFleetKind.Trailer) == 0)
                _tab = Tab.Trucks;
            var key = new BuildKey(this, current, isDemo, root.rect.size);
            if (_hasBuilt && _content != null && key.Equals(_builtFor) && (!_confirming || _confirm != null) && (!MapShopPurchase.TryReceipt(out _) || _receipt != null) && (_openPack.Length == 0 || _packWindow != null))
                return;
            _builtFor = key;
            _hasBuilt = true;

            if (_listContent != null)
                _listScroll = _listContent.anchoredPosition.y;
            Clear();

            var fleet = CurrentFleet(out _demo);
            _shown = fleet;
            _statusText = _demo ? Line(OpsContent.FleetDemo) : StatusCopy(fleet);

            _content = Node(root, "FleetContent");
            Stretch(_content);

            // The glass panel behind everything, over the management panel's whole frame (its chrome stays above).
            var w = root.rect.width / _unit;
            var h = root.rect.height / _unit;
            _backdrop = UiGlass.Panel(_content, "FleetGlass", _unit, out _);
            PutCanvas(_backdrop, -_pad, _top, root.rect.width + _pad * 2f, root.rect.height + _top + _pad);

            // The title row: in the management panel's chrome row, else a row of its own.
            float bodyTop;
            float headX;
            float headW;
            if (_bandLeft >= 0f)
            {
                headX = (_bandLeft - _pad) / _unit;
                headW = Mathf.Max(0f, w + (_pad * 2f - _bandLeft - _bandRight) / _unit);
                _head = Node(_content, "FleetHead");
                PutCanvas(_head, _bandLeft - _pad, _top - _pad, headW * _unit, _touch);
                bodyTop = 0f;
            }
            else
            {
                headX = 0f;
                headW = w;
                _head = Node(_content, "FleetHead");
                Put(_head, 0f, 0f, w, UiMetrics.MinTouch);
                bodyTop = UiMetrics.MinTouch + 6f;
            }

            if (_page == Page.Shop)
                BuildShop(w, h, bodyTop, headX + headW);
            else
                BuildFleet(fleet, w, h, bodyTop, headW);

            if (MapShopPurchase.TryReceipt(out var receipt))
                BuildReceipt(receipt);
            else if (_confirming)
                BuildConfirm();
            else if (_openPack.Length > 0)
                BuildPackWindow();
        }

        void Clear()
        {
            // A window that is only drawn again keeps its place: what opened over it (a celebration, a question) stays over it.
            var window = _packWindow != null ? _packWindow : _confirm != null ? _confirm : _receipt;
            _windowPlace = window != null ? window.GetSiblingIndex() : -1;
            CloseConfirmWindow();
            _rows.Clear();
            _rowTitle.Clear();
            _rowMeta.Clear();
            _rowIds.Clear();
            _facts.Clear();
            _shopButtons.Clear();
            _shelf = null;
            _shopScroll = null;
            for (var i = 0; i < _partFill.Length; i++)
            {
                _partFill[i] = null;
                _partLabel[i] = null;
            }

            _list = null;
            _listContent = null;
            _detail = null;
            _detailScroll = null;
            _detailScrollRect = null;
            _detailName = null;
            _scene = null;
            _roadDone = null;
            _counted.Clear();
            _focus = null;
            _focusLabel = null;
            _back = null;
            _backLabel = null;
            _split = false;
            if (_content == null)
                return;
            Discard(_content.gameObject);
            _content = null;
        }

        static void Discard(GameObject item)
        {
            if (item == null)
                return;
            item.SetActive(false);
            if (Application.isPlaying)
                Destroy(item);
            else
                DestroyImmediate(item);
        }

        void CloseConfirmWindow()
        {
            if (_confirm != null)
                Discard(_confirm.gameObject);
            _confirm = null;
            if (_receipt != null)
                Discard(_receipt.gameObject);
            _receipt = null;
            if (_packWindow != null)
                Discard(_packWindow.gameObject);
            _packWindow = null;
            _packDetail = null;
        }

        // ---------------------------------------------------------------- Fleet page

        void BuildFleet(MapFleetSnapshot fleet, float w, float h, float bodyTop, float headW)
        {
            var ready = fleet.Status == MapFleetStatus.Ready && fleet.Assets != null && fleet.Assets.Length > 0;
            BuildFleetHead(fleet, headW, ready);
            var bodyH = h - bodyTop;
            if (!ready)
            {
                FleetStateBlock(fleet, 0f, bodyTop, w, bodyH);
                return;
            }

            var cpp = _unit;
            var widthCanvas = w * _unit;
            _split = _expanded && MapJobsLayout.Split(widthCanvas, cpp);
            _listFraction = MapJobsLayout.ListFraction(widthCanvas, cpp);
            var kind = KindOf(_tab);
            var selected = EffectiveSelection(fleet);
            var hasSelection = fleet.TryGet(selected, out var asset);
            var stacked = _expanded && _detailPage && !_split && hasSelection;
            var showDetail = _expanded && hasSelection && (_split || stacked);

            if (stacked)
            {
                // A narrow panel: the detail alone, with the way back to the list at its top.
                _back = UiButtons.Link(_content, "FleetBack", _unit);
                var face = _back.GetComponent<UiButtonFace>();
                _backLabel = face.Label;
                _backLabel.text = "\u2039 " + Line(OpsContent.FleetBack);
                _backLabel.alignment = TextAnchor.MiddleLeft;
                _back.onClick.AddListener(ShowList);
                var backW = Mathf.Min(w, Mathf.Max(UiMetrics.MinTouch * 2f, _backLabel.preferredWidth / _unit + 12f));
                Put((RectTransform)_back.transform, 0f, bodyTop, backW, UiMetrics.MinTouch);
                Detail(fleet, asset, 0f, bodyTop + UiMetrics.MinTouch + 4f, w, bodyH - UiMetrics.MinTouch - 4f);
                return;
            }

            // An empty tab keeps the tab row as wide as it is over a list: it does not jump when a tab is opened.
            var listW = _split ? _listFraction * w - 5f : w;
            Tabs(0f, bodyTop, listW, Count(fleet, MapFleetKind.Trailer) > 0);
            var listTop = bodyTop + TabsHeight + 8f;
            var listH = bodyH - TabsHeight - 8f;
            if (Count(fleet, kind) == 0)
            {
                // Only an empty tab can be empty here (a fleet with no asset at all shows the state block above), and
                // never the Trailers tab, which goes with the last trailer.
                StateBlock(0f, listTop, w, listH, KindIcon(kind), MapHudPalette.InkSecondary, EmptyTabCopy(kind), Line(OpsContent.FleetEmptyShopLink), false, OpenShop);
                return;
            }

            List(fleet, kind, selected, listTop, listW, listH, _split);
            if (showDetail)
            {
                var x = _listFraction * w + 5f;
                Detail(fleet, asset, x, bodyTop, w - x, bodyH);
                _detail.anchorMin = new Vector2(_listFraction, 0f);
                _detail.anchorMax = Vector2.one;
                _detail.offsetMin = new Vector2(5f * _unit, 0f);
                _detail.offsetMax = new Vector2(0f, -bodyTop * _unit);
            }
        }

        /// <summary>The title row: the counters (when there is room) and "Buy"; with the demo note if it fits.</summary>
        void BuildFleetHead(MapFleetSnapshot fleet, float headW, bool ready)
        {
            var buyText = Line(OpsContent.FleetBuy);
            var buy = UiButtons.Secondary(_head, "FleetBuy", _unit);
            var face = buy.GetComponent<UiButtonFace>();
            face.Label.text = buyText;
            var buyW = Mathf.Max(88f, face.Label.preferredWidth / _unit + 32f);
            var headH = ((RectTransform)_head).rect.height / _unit;
            var buyX = headW - buyW;
            if (buyX >= 0f)
            {
                Put((RectTransform)buy.transform, buyX, (headH - UiMetrics.SecondaryHeight) * 0.5f, buyW, UiMetrics.SecondaryHeight);
                buy.onClick.AddListener(OpenShop);
            }
            else
            {
                Discard(buy.gameObject);
                buyX = headW;
            }

            if (!ready)
                return;

            var room = buyX - 12f;
            var x = 0f;
            x = Counter(x, room, headH, UiIcons.Truck, Format(OpsContent.FleetCountTrucks, Count(fleet, MapFleetKind.Truck)));
            if (x < 0f)
                return;
            x = Counter(x, room, headH, UiIcons.Staff, Format(OpsContent.FleetCountDrivers, Count(fleet, MapFleetKind.Driver)));
            if (x < 0f)
                return;
            x = Counter(x, room, headH, UiIcons.Duration, Format(OpsContent.FleetCountIdle, fleet.AvailableVehicleCount));
            if (x < 0f || !_demo)
                return;

            // No session: the demo note, quiet, when it fits.
            var note = UiGlass.Label(_head, "FleetDemoNote", UiType.Label, _unit);
            note.text = _statusText;
            var noteW = note.preferredWidth / _unit + 2f;
            if (x + 4f + noteW > room)
            {
                Discard(note.gameObject);
                return;
            }

            Put(note.rectTransform, x + 4f, 0f, noteW, headH);
        }

        /// <summary>One counter (icon and "4 trucks"); returns where the next one starts, or -1 when it did not fit.</summary>
        float Counter(float x, float room, float headH, string icon, string text)
        {
            var label = UiGlass.Label(_head, "FleetCounter", UiType.Secondary, _unit);
            label.text = text;
            var width = label.preferredWidth / _unit + 2f;
            if (x + UiMetrics.IconRow + UiMetrics.GapIcon + width > room)
            {
                Discard(label.gameObject);
                return -1f;
            }

            var image = UiGlass.Icon(_head, "FleetCounterIcon", icon, UiMetrics.IconRow, MapHudPalette.InkSecondary, _unit);
            Put((RectTransform)image.transform, x, (headH - UiMetrics.IconRow) * 0.5f, UiMetrics.IconRow, UiMetrics.IconRow);
            Put(label.rectTransform, x + UiMetrics.IconRow + UiMetrics.GapIcon, 0f, width, headH);
            return x + UiMetrics.IconRow + UiMetrics.GapIcon + width + 12f;
        }

        /// <summary>Trucks and drivers, and the trailers only for a player who has one (28 Dec: none is sold in v2.0).</summary>
        void Tabs(float x, float y, float width, bool trailers)
        {
            var segment = UiGlass.Badge(_content, "FleetTabs", _unit, out _);
            Put(segment, x, y, width, TabsHeight);
            var cell = (width - 4f) / (trailers ? 3f : 2f);
            TabCell(segment, 2f, cell, Tab.Trucks, OpsContent.FleetTabTrucks);
            TabCell(segment, 2f + cell, cell, Tab.Drivers, OpsContent.FleetTabDrivers);
            if (trailers)
                TabCell(segment, 2f + cell * 2f, cell, Tab.Trailers, OpsContent.FleetTabTrailers);
        }

        void TabCell(RectTransform segment, float x, float width, Tab tab, string key)
        {
            var on = _tab == tab;
            var cell = OverlayWidgets.Image(segment, "FleetTab" + tab, on ? MapHudPalette.CyanFill : OverlayWidgets.Clear, false, true);
            UiShapes.Round(cell, UiShapes.Fill(), UiMetrics.RadiusBadge * _unit);
            Put((RectTransform)cell.transform, x, 2f, width, TabsHeight - 4f);
            // The cell is 28 pt high; an invisible area takes touches on 44 pt (8 pt above and below).
            var hit = OverlayWidgets.Image(cell.transform, "Hit", OverlayWidgets.Clear, false, true);
            var hitRect = (RectTransform)hit.transform;
            Stretch(hitRect);
            var grow = (UiMetrics.MinTouch - (TabsHeight - 4f)) * 0.5f * _unit;
            hitRect.offsetMin = new Vector2(0f, -grow);
            hitRect.offsetMax = new Vector2(0f, grow);
            var button = cell.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => SetTab(tab));
            var label = UiGlass.Label(cell.transform, "Label", on ? UiType.TabSelected : UiType.Tab, _unit);
            label.fontSize = UiType.Secondary.FontSize(_unit);
            label.color = on ? MapHudPalette.Cyan : MapHudPalette.InkSecondary;
            label.alignment = TextAnchor.MiddleCenter;
            label.text = Line(key);
            Stretch(label.rectTransform);
            MapManagementLayout.ClipLabel(label);
        }

        void List(MapFleetSnapshot fleet, MapFleetKind kind, string selected, float y, float listW, float listH, bool beside)
        {
            _list = Node(_content, "FleetList");
            if (beside)
            {
                _list.anchorMin = new Vector2(0f, 0f);
                _list.anchorMax = new Vector2(_listFraction, 1f);
                _list.offsetMin = Vector2.zero;
                _list.offsetMax = new Vector2(-5f * _unit, -y * _unit);
            }
            else
            {
                Put(_list, 0f, y, listW, listH);
            }

            _list.gameObject.AddComponent<RectMask2D>();
            var hit = _list.gameObject.AddComponent<Image>();
            hit.color = OverlayWidgets.Clear;
            _listContent = Node(_list, "FleetCards");
            // Full width before the cards: a card's labels are fitted to the width they have when they are made.
            _listContent.anchorMin = new Vector2(0f, 1f);
            _listContent.anchorMax = new Vector2(1f, 1f);
            _listContent.pivot = new Vector2(0.5f, 1f);
            _listContent.sizeDelta = Vector2.zero;
            _listContent.anchoredPosition = Vector2.zero;
            var scroll = _list.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = _list;
            scroll.content = _listContent;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 24f;

            var road = CurrentRoad(_demo);
            var top = 0f;
            var chosen = -1f;
            for (var i = 0; i < fleet.Assets.Length && _rows.Count < MaxRows; i++)
            {
                var asset = fleet.Assets[i];
                if (KindForTab(asset.Kind) != kind)
                    continue;
                AssetCard(top, listW, fleet, road, asset, asset.AssetId == selected);
                if (asset.AssetId == selected)
                    chosen = top;
                top += CardHeight + CardGap;
            }

            var height = Mathf.Max(0f, top - CardGap);
            _listContent.sizeDelta = new Vector2(0f, height * _unit);
            var max = Mathf.Max(0f, (height - listH) * _unit);
            // A newly chosen card (picked on the map, say) comes into view; otherwise the list stays where it was left.
            if (chosen >= 0f && selected != _listChosen)
                _listScroll = Mathf.Clamp(_listScroll, (chosen + CardHeight - listH) * _unit, chosen * _unit);
            _listChosen = selected;
            _listContent.anchoredPosition = new Vector2(0f, Mathf.Clamp(_listScroll, 0f, max));
            scroll.vertical = height > listH + 0.5f;
        }

        void AssetCard(float y, float width, MapFleetSnapshot fleet, MapRoadDeliverySnapshot road, MapFleetAsset asset, bool selected)
        {
            var card = UiGlass.Card(_listContent, "FleetCard", _unit, out var fill);
            card.anchorMin = new Vector2(0f, 1f);
            card.anchorMax = new Vector2(1f, 1f);
            card.pivot = new Vector2(0.5f, 1f);
            card.sizeDelta = new Vector2(0f, CardHeight * _unit);
            card.anchoredPosition = new Vector2(0f, -y * _unit);
            if (selected)
            {
                fill.color = MapHudPalette.CyanFill;
                var line = card.Find("Line");
                if (line != null)
                    line.GetComponent<Image>().color = MapHudPalette.Cyan;
            }

            var button = card.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = fill;
            var id = asset.AssetId;
            button.onClick.AddListener(() => Select(id));

            var duty = MapFleetDuties.Of(fleet, asset, road, out var delivery);
            Scene(card, FleetPictures.Of(asset.Kind, duty), RowInset, RowInset, RowPicture, CardHeight - RowInset * 2f, UiMetrics.RadiusCard - RowInset * 0.5f);

            // The plate (or name), and at the row's end the truck's driver or the driver's truck: who shares the job, else who came with it.
            const float textX = RowInset + RowPicture + 10f;
            var name = Title(card, HasPlate(asset), NameCopy(fleet, asset), UiType.CardTitleStrong, RowPlateHeight, _unit, out var plate, out var nameW, asset.PlateCountry);
            var partner = PartnerOf(fleet, asset);
            if (partner.Length > 0)
            {
                var with = UiGlass.Label(card, "Partner", UiType.Label, _unit);
                with.color = MapHudPalette.InkSecondary;
                with.alignment = TextAnchor.MiddleRight;
                with.text = partner;
                var partnerW = MapTextFit.Width(with, partner) / _unit + 1f;
                if (textX + nameW + 10f + partnerW <= width - 12f)
                {
                    with.rectTransform.anchorMin = with.rectTransform.anchorMax = with.rectTransform.pivot = Vector2.one;
                    with.rectTransform.sizeDelta = new Vector2(partnerW * _unit, 20f * _unit);
                    with.rectTransform.anchoredPosition = new Vector2(-12f * _unit, -5f * _unit);
                }
                else
                {
                    Discard(with.gameObject);
                }
            }

            if (plate != null)
            {
                PutLeft(plate, textX, 5f, nameW, RowPlateHeight);
            }
            else
            {
                PutRow(name.rectTransform, textX, 5f, 10f, 20f);
                MapManagementLayout.ClipLabel(name);
            }

            var arrived = Arrived(duty, delivery);
            var dot = OverlayWidgets.Image(card, "Dot", arrived ? MapHudPalette.Amber : DutyColor(duty), false, false);
            UiShapes.Round(dot, UiShapes.Fill(), UiMetrics.StatusDot * 0.5f * _unit);
            PutLeft((RectTransform)dot.transform, textX, 32f, UiMetrics.StatusDot, UiMetrics.StatusDot);
            var meta = UiGlass.Label(card, "Meta", UiType.Label, _unit);
            meta.color = MapHudPalette.InkSecondary;
            PutRow(meta.rectTransform, textX + UiMetrics.StatusDot + 5f, 27f, 10f, 16f);
            if (arrived)
                meta.text = MapDispatchCopy.Join(Line(OpsContent.RouteArrivalReady), CityCopy(delivery.DestinationCityId));
            else if (duty == MapFleetDuty.OnDelivery && TryArrival(delivery, _demo, out var arrival))
                Count(meta, arrival, DutyCopy(asset, duty));
            else
                meta.text = RowMeta(asset, duty);
            MapManagementLayout.ClipLabel(meta);

            _rows.Add(card);
            _rowTitle.Add(name);
            _rowMeta.Add(meta);
            _rowIds.Add(asset.AssetId);
        }

        void Detail(MapFleetSnapshot fleet, MapFleetAsset asset, float x, float y, float w, float h)
        {
            var demo = _demo;
            var road = CurrentRoad(demo);
            _detail = UiGlass.Card(_content, "FleetDetail", _unit, out _);
            Put(_detail, x, y, w, h);
            var duty = MapFleetDuties.Of(fleet, asset, road, out var delivery);

            // What it is doing, as a picture over the whole card; the words stand on its darkened left.
            var picture = FleetPictures.Of(asset.Kind, duty);
            var window = Scene(_detail, picture, 0f, 0f, w, h, UiMetrics.RadiusCard);
            _scene = window.GetComponentInChildren<RawImage>();
            _scenePart = _scene.uvRect;
            if (picture != _sceneShown || asset.AssetId != _sceneOf)
                _sceneSince = Time.unscaledTime;
            _sceneShown = picture;
            _sceneOf = asset.AssetId;
            Stretch(window);
            var words = Mathf.Max(w * WordsShare, Mathf.Min(w, WordsMin));
            Shade(window, words, h);

            // How far along the road it is: a thin line along the card's foot, from the backend's start and arrival.
            var hasDelivery = duty == MapFleetDuty.OnDelivery;
            var hasArrival = TryArrival(delivery, demo, out var arrival) && hasDelivery;
            if (hasArrival && TryStart(delivery, demo, arrival, out var started))
            {
                var track = OverlayWidgets.Image(window, "RoadTrack", MapHudPalette.Well, false, false);
                track.rectTransform.anchorMin = Vector2.zero;
                track.rectTransform.anchorMax = new Vector2(1f, 0f);
                track.rectTransform.pivot = Vector2.zero;
                track.rectTransform.sizeDelta = new Vector2(0f, RoadLine * _unit);
                track.rectTransform.anchoredPosition = Vector2.zero;
                var done = OverlayWidgets.Image(track.transform, "RoadDone", MapHudPalette.Cyan, false, false);
                _roadDone = done.rectTransform;
                _roadDone.anchorMin = Vector2.zero;
                _roadDone.offsetMin = Vector2.zero;
                _roadDone.offsetMax = Vector2.zero;
                _roadStart = started;
                _roadEnd = arrival;
                ShowRoad();
            }

            var cells = new List<KeyValuePair<string, string>>(4);
            if (asset.Kind == MapFleetKind.Truck)
            {
                cells.Add(Pair(OpsContent.FleetLabelDriver, PartnerName(fleet, asset, MapFleetKind.Driver, OpsContent.FleetDriverNone)));
                // "No trailer" under a picture of a truck with one says nothing to a player who has none.
                if (Count(fleet, MapFleetKind.Trailer) > 0)
                    cells.Add(Pair(OpsContent.FleetLabelTrailer, PartnerName(fleet, asset, MapFleetKind.Trailer, OpsContent.FleetTrailerNone)));
            }
            else
            {
                cells.Add(Pair(OpsContent.FleetLabelTruck, PartnerName(fleet, asset, MapFleetKind.Truck, OpsContent.FleetTruckNone)));
                // On the road its place is the road: the route and the arrival under it say more than "Location unknown".
                cells.Add(Pair(OpsContent.FleetLocation, hasDelivery && !asset.HasGps && !asset.HasKnownCity ? Line(OpsContent.FleetLocationRoad) : LocationCopy(asset)));
            }

            cells.Add(Pair(OpsContent.FleetRoute, hasDelivery ? RouteCopy(delivery) : Line(OpsContent.FleetRouteNone)));
            var arrivalIndex = -1;
            if (hasArrival)
            {
                arrivalIndex = cells.Count;
                cells.Add(Pair(OpsContent.FleetArrival, Arrived(duty, delivery) ? Line(OpsContent.RouteArrivalReady) : MapCountdownCopy.LeftWithClock(arrival, LocaleService.CurrentCulture, Line)));
            }

            // One action: show it on the map (its reported position, else its city). It stands under the words, clear of
            // the picture; a short card has it in the lower right with the words beside it; where neither has room the
            // words scroll above it.
            var contentH = DetailPad + FactsTop + cells.Count * FactRow + 4f;
            var actionTop = h;
            var actionX = w;
            var above = true;
            if (asset.HasGps || asset.HasKnownCity)
            {
                _focus = UiButtons.Secondary(_detail, "FleetShowOnMap", _unit);
                var face = _focus.GetComponent<UiButtonFace>();
                _focusLabel = face.Label;
                _focusLabel.text = Line(OpsContent.FleetShowOnMap);
                var bw = Mathf.Min(w - DetailPad * 2f, Mathf.Max(150f, _focusLabel.preferredWidth / _unit + 32f));
                actionTop = h - DetailPad - UiMetrics.SecondaryHeight;
                above = contentH <= actionTop;
                actionX = above ? DetailPad : w - DetailPad - bw;
                Put((RectTransform)_focus.transform, actionX, actionTop, bw, UiMetrics.SecondaryHeight);
                _focus.onClick.AddListener(() => TryFocusSelected());
            }

            var beside = !above && contentH <= h && actionX - 8f >= WordsMin;
            var column = beside ? Mathf.Min(words, actionX - 8f) : above ? words : Mathf.Max(words, w - DetailPad);
            var viewH = beside ? h : actionTop - (actionTop < h && !above ? 4f : 0f);
            _detailScroll = Node(_detail, "FleetDetailScroll");
            Put(_detailScroll, 0f, 0f, column, viewH);
            _detailScroll.gameObject.AddComponent<RectMask2D>();
            var hit = _detailScroll.gameObject.AddComponent<Image>();
            hit.color = OverlayWidgets.Clear;
            var content = Node(_detailScroll, "FleetDetailContent");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = new Vector2(0f, contentH * _unit);
            content.anchoredPosition = Vector2.zero;
            _detailScrollRect = _detailScroll.gameObject.AddComponent<ScrollRect>();
            _detailScrollRect.viewport = _detailScroll;
            _detailScrollRect.content = content;
            _detailScrollRect.horizontal = false;
            _detailScrollRect.movementType = ScrollRect.MovementType.Clamped;
            _detailScrollRect.scrollSensitivity = 24f;
            _detailScrollRect.vertical = contentH > viewH + 0.5f;

            _detailName = Title(content, HasPlate(asset), NameCopy(fleet, asset), UiType.PanelTitle, DetailPlateHeight, _unit, out var plate, out var nameW, asset.PlateCountry);
            if (plate != null)
            {
                Put(plate, DetailPad, DetailPad, nameW, DetailPlateHeight);
            }
            else
            {
                Put(_detailName.rectTransform, DetailPad, DetailPad, column - DetailPad, DetailPlateHeight);
                MapPackWidgets.FitLine(_detailName, UiType.Body.Size, _unit);
            }

            var pill = UiGlass.Badge(content, "Status", _unit, out _);
            var status = UiGlass.Label(pill, "Text", UiType.BadgeStrong, _unit);
            var arrivedNow = Arrived(duty, delivery);
            status.text = arrivedNow ? Line(OpsContent.RouteArrivalReady) : DutyCopy(asset, duty);
            status.color = arrivedNow ? MapHudPalette.Amber : duty == MapFleetDuty.OnDelivery ? MapHudPalette.Cyan : duty == MapFleetDuty.Maintenance ? MapHudPalette.Warn : MapHudPalette.Ink;
            var pillW = Mathf.Min(column - DetailPad, status.preferredWidth / _unit + 26f);
            const float pillH = UiMetrics.BadgeHeight + 2f;
            Put(pill, DetailPad, DetailPad + DetailPlateHeight + 6f, Mathf.Max(8f, pillW), pillH);
            var dot = OverlayWidgets.Image(pill, "Dot", arrivedNow ? MapHudPalette.Amber : DutyColor(duty), false, false);
            UiShapes.Round(dot, UiShapes.Fill(), UiMetrics.StatusDot * 0.5f * _unit);
            Put((RectTransform)dot.transform, 8f, (pillH - UiMetrics.StatusDot) * 0.5f, UiMetrics.StatusDot, UiMetrics.StatusDot);
            Put(status.rectTransform, 18f, 0f, Mathf.Max(8f, pillW - 20f), pillH);
            MapManagementLayout.ClipLabel(status);
            _facts.Add(status.text);

            // The facts, one line each: what it is, then its value; the values start under one another.
            var labels = new Text[cells.Count];
            var labelW = 0f;
            for (var i = 0; i < cells.Count; i++)
            {
                labels[i] = UiGlass.Label(content, "FactLabel", UiType.Secondary, _unit);
                labels[i].color = MapHudPalette.InkSecondary;
                labels[i].text = Line(cells[i].Key);
                labelW = Mathf.Max(labelW, MapTextFit.Width(labels[i], labels[i].text) / _unit + 1f);
            }

            var valueX = DetailPad + labelW + 10f;
            for (var i = 0; i < cells.Count; i++)
            {
                var fy = DetailPad + FactsTop + i * FactRow;
                Put(labels[i].rectTransform, DetailPad, fy, labelW, FactRow);
                var value = UiGlass.Label(content, "FactValue", UiType.Body, _unit);
                value.color = i == arrivalIndex ? MapHudPalette.Cyan : MapHudPalette.Ink;
                value.text = cells[i].Value;
                Put(value.rectTransform, valueX, fy, Mathf.Max(8f, column - valueX), FactRow);
                MapPackWidgets.FitLine(value, UiType.MinPoints, _unit);
                if (i == arrivalIndex && !arrivedNow)
                    Count(value, arrival, null);
                _facts.Add(labels[i].text + ": " + cells[i].Value);
            }
        }

        /// <summary>
        /// The picture of what an asset is doing in rounded corners: the whole of it in the detail, its middle in a row. A
        /// list row's picture is drawn from the texture's small copies.
        /// </summary>
        RectTransform Scene(RectTransform parent, string picture, float x, float y, float w, float h, float radius)
        {
            var window = MapPackWidgets.Window(parent, "Scene", x, y, w, h, radius, MapPackWidgets.Base, _unit);
            var line = parent.Find("Line");
            if (line != null)
                window.SetSiblingIndex(line.GetSiblingIndex());
            var image = MapPackWidgets.Picture(window, "Picture", FleetPictures.Get(picture), 0f, 0f, w, h, 0.62f, 0.5f, _unit);
            if (h < SmallPicture)
                image.uvRect = FleetPictures.Close(picture, w / Mathf.Max(1f, h));
            else
                Stretch(image.rectTransform);
            return window;
        }

        /// <summary>
        /// The dark the words stand on: even under them, then lifting to the picture in steps the eye takes as one slope
        /// (one straight run of alpha looks like an edge, because light adds up in linear space).
        /// </summary>
        void Shade(RectTransform window, float words, float h)
        {
            var from = words * 0.52f;
            var step = words * 0.60f / (ShadeSteps.Length - 1);
            var tone = MapPackWidgets.Base;
            tone.a = ShadeSteps[0];
            var under = OverlayWidgets.Image(window, "WordsShade", tone, false, false);
            Put(under.rectTransform, 0f, 0f, from, h);
            for (var i = 1; i < ShadeSteps.Length; i++)
            {
                var next = tone;
                next.a = ShadeSteps[i];
                var melt = OverlayWidgets.Image(window, "EdgeShade", Color.white, false, false);
                Put(melt.rectTransform, from + step * (i - 1), 0f, step, h);
                melt.gameObject.AddComponent<UiVerticalGradient>().SetSideways(tone, next);
                tone = next;
            }
        }

        static readonly float[] ShadeSteps = { 0.93f, 0.88f, 0.76f, 0.58f, 0.35f, 0.14f, 0f };

        /// <summary>
        /// A truck's plate as a plate (white, with the blue band and the country the server sent), any other name as a line of text. Returns the text;
        /// <paramref name="plate"/> is null for a plain name and <paramref name="width"/> is what it takes, in points.
        /// </summary>
        internal static Text Title(RectTransform parent, bool asPlate, string text, UiTextStyle style, float height, float unit, out RectTransform plate, out float width, string country = "")
        {
            plate = null;
            if (!asPlate)
            {
                var name = UiGlass.Label(parent, "Name", style, unit);
                name.text = text;
                width = MapTextFit.Width(name, text) / unit + 1f;
                return name;
            }

            var face = OverlayWidgets.Image(parent, "Plate", PlateFace, false, false);
            UiShapes.Round(face, UiShapes.Fill(), PlateRadius * unit);
            plate = face.rectTransform;
            var strip = OverlayWidgets.Image(plate, "Strip", PlateStrip, false, false);
            UiShapes.Round(strip, UiShapes.Fill(), PlateRadius * unit * 0.7f);
            var stripW = country.Length > 0 ? PlateBand : height * 0.30f;
            MapPackWidgets.Put(strip.rectTransform, 1.5f, 1.5f, stripW, height - 3f, unit);
            if (country.Length > 0)
            {
                var code = UiGlass.Label(strip.rectTransform, "Country", UiType.Label, unit);
                code.fontSize = Mathf.CeilToInt(UiType.MinPoints * unit);
                code.color = Color.white;
                code.alignment = TextAnchor.MiddleCenter;
                code.text = country;
                OverlayWidgets.Stretch(code.rectTransform);
            }

            var label = UiGlass.Label(plate, "Name", style, unit);
            label.color = PlateInk;
            label.text = text;
            var textW = MapTextFit.Width(label, text) / unit + 1f;
            var gap = height * 0.24f;
            width = 1.5f + stripW + gap + textW + gap + 1f;
            MapPackWidgets.Put(label.rectTransform, 1.5f + stripW + gap, 0f, textW, height, unit);
            return label;
        }

        static bool HasPlate(MapFleetAsset asset)
        {
            return asset.Kind == MapFleetKind.Truck && !string.IsNullOrEmpty(asset.Plate);
        }

        /// <summary>The driver of a truck, the truck of a driver or trailer, when they share an assignment.</summary>
        static string PartnerOf(MapFleetSnapshot fleet, MapFleetAsset asset)
        {
            var kind = asset.Kind == MapFleetKind.Truck ? MapFleetKind.Driver : MapFleetKind.Truck;
            return MapFleetDuties.TryPartner(fleet, asset, kind, out var partner) || MapFleetDuties.TryOwn(fleet, asset, kind, out partner)
                ? NameCopy(fleet, partner)
                : "";
        }

        // ---------------------------------------------------------------- What moves while the screen stands

        struct Counted
        {
            public Text Label;
            public System.DateTime Arrival;

            /// <summary>A row's duty ("On delivery · 12 min"); null: the detail's line with the clock time.</summary>
            public string Duty;
            public long Shown;
        }

        /// <summary>A line that counts down to an arrival: written now and again whenever its minutes change.</summary>
        void Count(Text label, System.DateTime arrival, string duty)
        {
            var counted = new Counted { Label = label, Arrival = arrival, Duty = duty };
            counted.Shown = MapCountdownCopy.Bucket(ClientServerClock.Until(arrival));
            if (duty != null)
                label.text = CountedCopy(counted);
            _counted.Add(counted);
        }

        static string CountedCopy(Counted counted)
        {
            var culture = LocaleService.CurrentCulture;
            if (counted.Duty == null)
                return MapCountdownCopy.ArrivalWithClock(counted.Arrival, culture, Line);
            var remaining = ClientServerClock.Until(counted.Arrival);
            var left = MapCountdownCopy.Short(remaining, culture, Line);
            return counted.Duty + " \u00b7 " + (left.Length > 0 ? left : MapCountdownCopy.Arrival(remaining, culture, Line));
        }

        /// <summary>Once a second: the countdowns whose minute changed and the road's line. Nothing is written otherwise.</summary>
        void Tick()
        {
            for (var i = 0; i < _counted.Count; i++)
            {
                var counted = _counted[i];
                if (counted.Label == null)
                    continue;
                var now = MapCountdownCopy.Bucket(ClientServerClock.Until(counted.Arrival));
                if (now == counted.Shown)
                    continue;
                counted.Shown = now;
                counted.Label.text = CountedCopy(counted);
                _counted[i] = counted;
            }

            ShowRoad();
        }

        void ShowRoad()
        {
            if (_roadDone == null)
                return;
            var share = MapRouteLayer.ScheduleShare(ClientServerClock.UtcNow.Ticks, _roadStart.Ticks, _roadEnd.Ticks, null, null, 0);
            _roadDone.anchorMax = new Vector2(share, 1f);
        }

        /// <summary>When the drive began, as the backend has it; the demo's delivery is a little past half way.</summary>
        static bool TryStart(MapRoadDeliveryItem delivery, bool demo, System.DateTime arrival, out System.DateTime start)
        {
            if (MapCountdownCopy.TryUtc(delivery.StartedAt, out start) && start < arrival)
                return true;
            start = arrival.AddMinutes(-28d);
            return demo;
        }

        /// <summary>A newly opened picture settles: it starts a little closer and eases out (still with effects off).</summary>
        void Settle()
        {
            if (_scene == null || _sceneSince < 0f)
                return;
            var t = (_effects ??= new FacilityEffectsSettings()).Current == FacilityEffectsQuality.Low ? 1f : Mathf.Clamp01((Time.unscaledTime - _sceneSince) / 0.45f);
            var closer = 0.06f * (1f - t) * (1f - t) * (1f - t);
            var part = _scenePart;
            _scene.uvRect = new Rect(part.x + part.width * closer * 0.62f, part.y + part.height * closer * 0.5f, part.width * (1f - closer), part.height * (1f - closer));
            if (t >= 1f)
                _sceneSince = -1f;
        }

        static KeyValuePair<string, string> Pair(string key, string value)
        {
            return new KeyValuePair<string, string>(key, value);
        }

        bool TryArrival(MapRoadDeliveryItem delivery, bool demo, out System.DateTime utc)
        {
            if (MapCountdownCopy.TryUtc(delivery.ExpectedArrivalAt, out utc))
                return true;

            // The demo delivery carries no arrival time; the demo shows one twelve minutes out (demo only).
            if (!demo)
                return false;
            if (!_hasDemoArrival)
            {
                _demoArrival = ClientServerClock.UtcNow.AddMinutes(12.4);
                _hasDemoArrival = true;
            }

            utc = _demoArrival;
            return true;
        }

        void FleetStateBlock(MapFleetSnapshot fleet, float x, float y, float w, float h)
        {
            switch (fleet.Status)
            {
                case MapFleetStatus.Loading:
                    StateBlock(x, y, w, h, UiIcons.Duration, MapHudPalette.InkSecondary, Line(OpsContent.FleetLoading), "", false, null);
                    return;
                case MapFleetStatus.Error:
                    var title = MapFleetStateRead.RateLimited ? Line(OpsContent.ReadErrorKey(true, OpsContent.FleetError)) : Line(OpsContent.FleetErrorTitle);
                    StateBlock(x, y, w, h, UiIcons.Offline, MapHudPalette.Warn, title, Line(OpsContent.FleetRetry), true, RetryFleet);
                    return;
                default:
                    StateBlock(x, y, w, h, UiIcons.Truck, MapHudPalette.InkSecondary, Line(OpsContent.FleetEmpty), Line(OpsContent.FleetEmptyShopLink), false, OpenShop);
                    return;
            }
        }

        void RetryFleet()
        {
            MapFleetStateRead.TryRefresh();
            Rebuild();
        }

        // ---------------------------------------------------------------- Shop page

        void BuildShop(float w, float h, float bodyTop, float headRight)
        {
            // "‹ Fleet" and the title where the module title sits (it steps aside while the Shop is open).
            var headH = ((RectTransform)_head).rect.height / _unit;
            var headTop = _bandLeft >= 0f ? -(_top - _pad) / _unit : 0f;
            var titleX = 2f;
            if (_shopFromFleet)
            {
                var back = UiButtons.Link(_content, "ShopBack", _unit);
                var backFace = back.GetComponent<UiButtonFace>();
                backFace.Label.text = "\u2039 " + Line(OpsContent.TitleFleet);
                backFace.Label.alignment = TextAnchor.MiddleLeft;
                back.onClick.AddListener(OpenFleet);
                var backW = Mathf.Max(UiMetrics.MinTouch, backFace.Label.preferredWidth / _unit + 8f);
                Put((RectTransform)back.transform, 0f, headTop, backW, headH);
                titleX = backW + 18f;
            }

            var title = UiGlass.Label(_content, "ShopTitle", UiType.PanelTitle, _unit);
            title.text = Line(OpsContent.ShopTitle);
            var titleW = title.preferredWidth / _unit + 2f;
            Put(title.rectTransform, titleX, headTop, titleW, headH);

            var bodyH = h - bodyTop;
            var shop = CurrentShop();
            var packs = MapPackShopStore.Current;
            if (packs.Status != MapPackShopStatus.Unconfigured)
            {
                BuildPackShop(w, bodyTop, bodyH, new Rect(titleX + titleW + 16f, headTop, headRight - titleX - titleW - 24f, headH), packs, shop);
                return;
            }

            switch (shop.Status)
            {
                case MapShopStatus.Loading:
                    StateBlock(0f, bodyTop, w, bodyH, UiIcons.Duration, MapHudPalette.InkSecondary, Line(OpsContent.ShopLoading), "", false, null);
                    return;
                case MapShopStatus.Error:
                case MapShopStatus.Unconfigured:
                    StateBlock(0f, bodyTop, w, bodyH, UiIcons.Offline, MapHudPalette.Warn, Line(OpsContent.ShopError), Line(OpsContent.FleetRetry), true, RetryShop);
                    return;
            }

            if (shop.Offers.Length == 0)
            {
                StateBlock(0f, bodyTop, w, bodyH, UiIcons.Truck, MapHudPalette.InkSecondary, Line(OpsContent.ShopEmpty), "", false, null);
                return;
            }

            var scroll = ShopList(w, bodyTop, bodyH, out var rows);
            var height = BuildOffers(rows, w, bodyH, shop.Offers);
            rows.sizeDelta = new Vector2(0f, height * _unit);
            scroll.vertical = height > bodyH + 0.5f;
        }

        /// <summary>
        /// The trucks and drivers: picture cards side by side on a phone's full panel, else one wide row each. Returns
        /// where they end, in points.
        /// </summary>
        float BuildOffers(RectTransform rows, float w, float bodyH, MapShopOffer[] offers)
        {
            var count = Mathf.Min(MaxRows, offers.Length);
            if (w < WideShop)
            {
                // Three rows fill the panel; more scroll.
                var rowH = Mathf.Clamp((bodyH - CardGap * 2f) / 3f, UiMetrics.MinTouch + 8f, ShopRowHeight + 6f);
                for (var i = 0; i < count; i++)
                    OfferRow(rows, i * (rowH + CardGap), w, rowH, offers[i], i);
                return count * (rowH + CardGap) - CardGap;
            }

            const float gap = 8f;
            var columns = Mathf.Clamp(count, 2, 3);
            var cardW = (w - gap * (columns - 1)) / columns;
            var cardH = Mathf.Clamp(bodyH, 160f, OfferCardHeight);
            var reasons = false;
            for (var i = 0; i < count; i++)
                reasons |= !Locked(offers[i]) && ReasonKey(offers[i]).Length > 0;
            for (var i = 0; i < count; i++)
                OfferCard(rows, i % columns * (cardW + gap), i / columns * (cardH + gap), cardW, cardH, reasons ? 64f : 54f, offers[i], i);
            return (count + columns - 1) / columns * (cardH + gap) - gap;
        }

        /// <summary>
        /// The Shop with packs, one part at a time: the packs, the Gold products (both <see cref="MapPackShelf"/>) or the
        /// trucks and drivers. The title row holds the way to each of the three.
        /// </summary>
        void BuildPackShop(float w, float bodyTop, float bodyH, Rect head, MapPackShopSnapshot packs, MapShopSnapshot shop)
        {
            // A compact panel's title row has no room for the parts: they take a row of their own under it.
            if (!BuildShopParts(head, false))
            {
                const float row = TabsHeight + 8f;
                BuildShopParts(new Rect(0f, bodyTop, w, TabsHeight), true);
                bodyTop += row;
                bodyH -= row;
            }

            _shopScroll = ShopList(w, bodyTop, bodyH, out var rows);
            var y = Mathf.Min(bodyH, StateHeight);
            if (_shopPart == TrucksPart)
            {
                // The trucks' own read is on its way, failed or empty: it says so on its page; the packs stay.
                if (shop.Status == MapShopStatus.Loading)
                    StateBlock(0f, 0f, w, y, UiIcons.Duration, MapHudPalette.InkSecondary, Line(OpsContent.ShopLoading), "", false, null, rows);
                else if (shop.Status != MapShopStatus.Ready)
                    StateBlock(0f, 0f, w, y, UiIcons.Offline, MapHudPalette.Warn, Line(OpsContent.ShopError), Line(OpsContent.FleetRetry), true, RetryShop, rows);
                else if (shop.Offers.Length == 0)
                    StateBlock(0f, 0f, w, y, UiIcons.Truck, MapHudPalette.InkSecondary, Line(OpsContent.ShopEmpty), "", false, null, rows);
                else
                    y = BuildOffers(rows, w, bodyH, shop.Offers);
            }
            else if (packs.Ready)
            {
                _shelf = MapPackShelf.Build(rows, w, bodyH, _unit, packs, _shopPart == GoldPart, OpenPack, BuyFromStore);
                y = _shelf.Bottom;
            }
            else if (packs.Status == MapPackShopStatus.Loading)
                StateBlock(0f, 0f, w, y, UiIcons.Duration, MapHudPalette.InkSecondary, Line(OpsContent.ShopLoading), "", false, null, rows);
            else
            {
                // The store is out of reach: its pages say so with a way to ask again; the trucks and drivers stay.
                StateBlock(0f, 0f, w, y, UiIcons.Offline, MapHudPalette.Warn, Line(OpsContent.StoreError), Line(OpsContent.FleetRetry), true, MapPackShopStore.Retry, rows);
            }

            rows.sizeDelta = new Vector2(0f, y * _unit);
            _shopScroll.vertical = y > bodyH + 0.5f;
            // The rows arriving again keep the page where the player left it.
            rows.anchoredPosition = new Vector2(0f, Mathf.Clamp(_shopScrolled, 0f, Mathf.Max(0f, (y - bodyH) * _unit)));
            _shopScroll.onValueChanged.AddListener(_ => _shopScrolled = _shopScroll != null ? _shopScroll.content.anchoredPosition.y : 0f);
        }

        /// <summary>
        /// "Packs | Gold | Trucks and drivers": one tap to each part, the open one lit. False when <paramref name="head"/>
        /// has no room for them; with <paramref name="squeeze"/> they share what there is.
        /// </summary>
        bool BuildShopParts(Rect head, bool squeeze)
        {
            var keys = new[] { OpsContent.StoreTabPacks, OpsContent.HudGold, OpsContent.StoreTabFleet };
            var widths = new float[keys.Length];
            var total = 4f;
            var probe = UiGlass.Label(_content, "Probe", UiType.TabSelected, _unit);
            probe.fontSize = UiType.Secondary.FontSize(_unit);
            for (var i = 0; i < keys.Length; i++)
            {
                widths[i] = Mathf.Max(UiMetrics.MinTouch + 8f, MapTextFit.Width(probe, Line(keys[i])) / _unit + 24f);
                total += widths[i];
            }

            Discard(probe.gameObject);
            if (total > head.width)
            {
                if (!squeeze)
                    return false;
                for (var i = 0; i < widths.Length; i++)
                    widths[i] *= (head.width - 4f) / (total - 4f);
                total = head.width;
            }

            var segment = UiGlass.Badge(_content, "ShopParts", _unit, out _);
            Put(segment, head.x + (head.width - total) * 0.5f, head.y + (head.height - TabsHeight) * 0.5f, total, TabsHeight);
            var x = 2f;
            for (var i = 0; i < keys.Length; i++)
            {
                var part = i;
                var cell = OverlayWidgets.Image(segment, "ShopPart" + i, OverlayWidgets.Clear, false, true);
                UiShapes.Round(cell, UiShapes.Fill(), UiMetrics.RadiusBadge * _unit);
                Put(cell.rectTransform, x, 2f, widths[i], TabsHeight - 4f);
                var hit = OverlayWidgets.Image(cell.transform, "Hit", OverlayWidgets.Clear, false, true);
                Stretch(hit.rectTransform);
                var grow = (UiMetrics.MinTouch - (TabsHeight - 4f)) * 0.5f * _unit;
                hit.rectTransform.offsetMin = new Vector2(0f, -grow);
                hit.rectTransform.offsetMax = new Vector2(0f, grow);
                var button = cell.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() => ShowShopPart(part));
                var label = UiGlass.Label(cell.transform, "Label", UiType.TabSelected, _unit);
                label.fontSize = UiType.Secondary.FontSize(_unit);
                label.alignment = TextAnchor.MiddleCenter;
                label.text = Line(keys[i]);
                Put(label.rectTransform, 4f, 0f, widths[i] - 8f, TabsHeight - 4f);
                MapTextFit.Line(label, label.text, label.fontSize, Mathf.RoundToInt(ShopTextFloor * _unit));
                _partFill[i] = cell;
                _partLabel[i] = label;
                x += widths[i];
            }

            PaintShopPart(_shopPart);
            return true;
        }

        void PaintShopPart(int part)
        {
            for (var i = 0; i < _partFill.Length; i++)
            {
                if (_partFill[i] == null)
                    continue;
                _partFill[i].color = i == part ? MapHudPalette.CyanFill : OverlayWidgets.Clear;
                _partLabel[i].color = i == part ? MapHudPalette.Cyan : MapHudPalette.InkSecondary;
            }
        }

        void BuildPackWindow()
        {
            var packs = MapPackShopStore.Current;
            if (_page != Page.Shop || !packs.Ready || !packs.TryPack(_openPack, out var pack))
            {
                _openPack = "";
                return;
            }

            _packWindow = Overlay("PackOverlay", out _);
            var veil = (RectTransform)_packWindow.Find("Veil");
            _packDetail = MapPackDetail.Build(_packWindow, -veil.offsetMax.y / _unit, _unit, packs, pack, ClosePack, BuyFromStore);
        }

        void BuyFromStore(string productId) => MapPackCheckout.Buy(transform, productId);

        ScrollRect ShopList(float w, float bodyTop, float bodyH, out RectTransform rows)
        {
            var viewport = Node(_content, "ShopList");
            Put(viewport, 0f, bodyTop, w, bodyH);
            viewport.gameObject.AddComponent<RectMask2D>();
            var hit = viewport.gameObject.AddComponent<Image>();
            hit.color = OverlayWidgets.Clear;
            rows = Node(viewport, "ShopRows");
            // Full width before the rows: a row's labels are fitted to the width they have when they are made.
            rows.anchorMin = new Vector2(0f, 1f);
            rows.anchorMax = new Vector2(1f, 1f);
            rows.pivot = new Vector2(0.5f, 1f);
            rows.sizeDelta = Vector2.zero;
            rows.anchoredPosition = Vector2.zero;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = rows;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 24f;
            return scroll;
        }

        void RetryShop()
        {
            MapAcquisitionOffersRead.OpenShop();
            Rebuild();
        }

        /// <summary>Card layout B (owner decision 1): one wide row per offer; picture, name and price, then its button or lock line.</summary>
        void OfferRow(RectTransform rows, float y, float w, float h, MapShopOffer offer, int index)
        {
            var card = UiGlass.Card(rows, "ShopOffer", _unit, out _);
            Put(card, 0f, y, w, h);
            const float pad = 10f;
            // A 16:9 screen's panel is narrow: the picture and the button give their width to the name and the price.
            var narrow = w < NarrowShopRow;
            var wellW = narrow ? 62f : Mathf.Min(w * 0.2f, h * 1.9f);
            OfferPicture(card, offer, pad * 0.6f, pad * 0.6f, wellW, h - pad * 1.2f, 0f, UiMetrics.RadiusBadge, default);

            var gap = narrow ? 8f : 12f;
            var textX = pad * 0.6f + wellW + gap;
            var actionW = Locked(offer) ? OfferLevel(card, w - pad, h, w * 0.5f, offer) : Mathf.Min(ShopButtonWidth, w * (narrow ? 0.32f : 0.36f));
            var textW = Mathf.Max(8f, w - textX - actionW - pad - gap);
            var hasReason = !Locked(offer) && ReasonKey(offer).Length > 0;
            // Narrow: the reason goes under the price, not beside it.
            var stacked = narrow && hasReason;
            var reasonW = hasReason && !stacked ? textW * 0.45f : 0f;
            var top = stacked ? h * 0.5f - 27f : h * 0.5f - 20f;
            textW -= reasonW;
            var name = UiGlass.Label(card, "Name", UiType.CardTitleStrong, _unit);
            name.text = OfferName(offer);
            Put(name.rectTransform, textX, top, textW, 20f);
            MapTextFit.Line(name, name.text, name.fontSize, Mathf.RoundToInt(ShopTextFloor * _unit));
            var price = UiGlass.Label(card, "Price", UiType.Balance, _unit);
            price.text = PriceCopy(offer);
            price.color = Locked(offer) ? MapHudPalette.InkMuted : MapHudPalette.Ink;
            Put(price.rectTransform, textX, top + (stacked ? 19f : 21f), textW, 20f);
            MapTextFit.Line(price, price.text, price.fontSize, Mathf.RoundToInt(ShopTextFloor * _unit));
            if (!Locked(offer))
                OfferAction(card, w - pad - actionW, h, actionW, offer, index, reasonW, stacked ? new Rect(textX, top + 38f, textW, 16f) : default);
        }

        /// <summary>A picture card: what is sold on top, its name and price at the foot with the button beside them.</summary>
        void OfferCard(RectTransform rows, float x, float y, float w, float h, float footH, MapShopOffer offer, int index)
        {
            const float pad = 12f;
            var card = OverlayWidgets.Node(rows, "ShopOffer");
            Put(card, x, y, w, h);
            OfferPicture(card, offer, 0f, 0f, w, h, h - footH, UiMetrics.RadiusPanel, MapPackWidgets.Base);
            UiGlass.Outline(card, MapHudPalette.Line, UiMetrics.RadiusPanel, UiMetrics.LineWidth, _unit).fillCenter = false;
            var foot = Node(card, "Foot");
            Put(foot, 0f, h - footH, w, footH);
            var actionW = Locked(offer) ? OfferLevel(foot, w - pad, footH - 6f, w * 0.6f, offer) : Mathf.Clamp(w * 0.36f, 104f, 132f);
            var textW = w - pad * 2f - actionW - 10f;
            var name = UiGlass.Label(foot, "Name", UiType.CardTitleStrong, _unit);
            name.text = OfferName(offer);
            Put(name.rectTransform, pad, 2f, textW, 20f);
            MapTextFit.Line(name, name.text, name.fontSize, Mathf.RoundToInt(ShopTextFloor * _unit));
            var price = UiGlass.Label(foot, "Price", UiType.Balance, _unit);
            price.text = PriceCopy(offer);
            price.color = Locked(offer) ? MapHudPalette.InkMuted : MapHudPalette.Ink;
            Put(price.rectTransform, pad, 22f, textW, 20f);
            MapTextFit.Line(price, price.text, price.fontSize, Mathf.RoundToInt(ShopTextFloor * _unit));
            if (!Locked(offer))
                OfferAction(foot, w - pad - actionW, footH - 6f, actionW, offer, index, 0f, new Rect(pad, 42f, textW, 16f));
        }

        /// <summary>
        /// What is sold: a new truck with its driver before it, or a driver alone. With a
        /// <paramref name="band"/> the picture is that high and melts into <paramref name="ground"/>, the window's own colour.
        /// </summary>
        void OfferPicture(RectTransform parent, MapShopOffer offer, float x, float y, float w, float h, float band, float radius, Color ground)
        {
            var window = Scene(parent, OfferScene(offer), x, y, w, h, radius);
            var picture = window.GetComponentInChildren<RawImage>();
            if (Locked(offer))
                picture.color = new Color(0.42f, 0.46f, 0.52f, 1f);
            if (band > 0f)
            {
                window.GetComponent<Image>().color = ground;
                picture.uvRect = FleetPictures.Band(OfferScene(offer), w / band);
                Put(picture.rectTransform, 0f, 0f, w, band);
                MapPackWidgets.Fade(window, ground, 0f, band - 28f, w, 28.5f, _unit);
            }
        }

        static string OfferScene(MapShopOffer offer)
        {
            if (offer.WithDriver)
                return FleetPictures.ShopTruck;
            return offer.Kind == MapFleetKind.Driver ? FleetPictures.ShopDriver : FleetPictures.Of(offer.Kind, MapFleetDuty.Idle);
        }

        /// <summary>
        /// "Level 5 required" in the button's place, ending at <paramref name="right"/>; returns its width. The words are
        /// whole on every card: the name beside them gives the room.
        /// </summary>
        float OfferLevel(RectTransform card, float right, float h, float most, MapShopOffer offer)
        {
            var text = UiGlass.Label(card, "Locked", UiLevelTag.Style, _unit);
            var tag = UiLevelTag.For(text);
            var line = IsGift(offer) ? Format(OpsContent.GoalGift, TeamGift.ComingLevel) : Format(OpsContent.ShopLocked, offer.RequiredLevel);
            var width = Mathf.Min(tag.Width(line, _unit), most * _unit);
            tag.Place(line, right * _unit - width, 0f, h * _unit, width, _unit);
            _shopButtons.Add(null);
            return width / _unit;
        }

        /// <summary>
        /// The row's state, from the offer alone: buy (amber), or off with its reason (short of LGC, starter fleet being
        /// set up, not available). A level-locked offer has no button: <see cref="OfferLevel"/>.
        /// </summary>
        void OfferAction(RectTransform card, float x, float h, float w, MapShopOffer offer, int index, float reasonW, Rect under)
        {
            var buy = UiButtons.Primary(card, "ShopBuy", _unit);
            var face = buy.GetComponent<UiButtonFace>();
            face.Label.text = Line(OpsContent.FleetBuy);
            var reason = ReasonKey(offer);
            Put((RectTransform)buy.transform, x, (h - UiMetrics.PrimaryHeight) * 0.5f, w, UiMetrics.PrimaryHeight);
            _shopButtons.Add(buy);
            if (reason.Length > 0)
            {
                // Beside the button, not under it: the row has no room for a third line.
                face.Disable(null);
                var why = UiGlass.Label(card, "Reason", UiType.Secondary, _unit);
                why.text = Line(reason);
                why.color = MapHudPalette.Warn;
                if (under.width > 0f)
                {
                    Put(why.rectTransform, under.x, under.y, under.width, under.height);
                    MapTextFit.Line(why, why.text, why.fontSize, Mathf.RoundToInt(10f * _unit));
                    return;
                }

                why.alignment = TextAnchor.MiddleRight;
                why.horizontalOverflow = HorizontalWrapMode.Wrap;
                Put(why.rectTransform, x - 12f - reasonW, 4f, reasonW, h - 8f);
                return;
            }

            if (MapAcquisitionOffersRead.Refreshing)
            {
                face.Load(Line(OpsContent.FleetBuy));
                return;
            }

            face.Enable();
            buy.onClick.AddListener(() => AskToBuy(index));
        }

        static string ReasonKey(MapShopOffer offer)
        {
            if (offer.Eligible)
                return MapShopPurchase.Sells(offer.CommandKind) ? "" : OpsContent.ShopUnavailable;
            if (offer.ShortOfFunds)
                return OpsContent.ShopInsufficient;
            if (offer.StarterPending)
                return OpsContent.ShopStarterPending;
            return OpsContent.ShopUnavailable;
        }

        /// <summary>The confirmation: a dim over the whole screen and an opaque window; Cancel and Buy. A refused try says why in the window.</summary>
        void BuildConfirm()
        {
            var message = MapShopPurchase.MessageFor(_confirmOffer.OfferId);
            var busy = MapShopPurchase.Busy;
            var canBuy = Buyable(_confirmOffer.OfferId, out var now);
            // Without a word to say, a window for an offer that is gone has nothing to ask.
            if (_page != Page.Shop || (!canBuy && !busy && message.Length == 0))
            {
                _confirming = false;
                return;
            }

            var offer = canBuy ? now : _confirmOffer;
            _confirm = Overlay("ShopConfirm", out var host);

            const float w = 340f;
            const float pad = 16f;
            const float band = 108f;
            var body = UiGlass.Label(_confirm, "Body", UiType.Body, _unit);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Overflow;
            body.alignment = TextAnchor.UpperLeft;
            body.text = message.Length > 0 ? Line(message) : ConfirmCopy(offer);
            if (message.Length > 0)
                body.color = MapHudPalette.Warn;
            ((RectTransform)body.transform).sizeDelta = new Vector2((w - pad * 2f) * _unit, 100f * _unit);
            var bodyH = Mathf.Max(UiType.Body.Line, body.preferredHeight / _unit) + 2f;
            // What is bought, the title, the sentence, then the buttons close under it (owner, round 2: a tighter gap).
            const float titleY = band + 6f;
            var h = titleY + 24f + 6f + bodyH + 14f + UiMetrics.PrimaryHeight + pad;
            var hostW = host.rect.width / _unit;
            var hostH = host.rect.height / _unit;
            var window = UiGlass.Panel(_confirm, "Window", _unit, out var fill);
            fill.color = new Color(MapHudPalette.Ground.r, MapHudPalette.Ground.g, MapHudPalette.Ground.b, 1f);
            Put(window, (hostW - w) * 0.5f, (hostH - h) * 0.5f, w, h);
            body.transform.SetParent(window, false);
            Put(body.rectTransform, pad, titleY + 30f, w - pad * 2f, bodyH);
            OfferPicture(window, offer, 1f, 1f, w - 2f, h - 2f, band, UiMetrics.RadiusPanel - 1f, fill.color);

            var title = UiGlass.Label(window, "Title", UiType.PanelTitle, _unit);
            title.text = Line(OpsContent.ShopConfirmTitle);
            Put(title.rectTransform, pad, titleY, w - pad * 2f, 24f);

            var bw = (w - pad * 2f - 10f) * 0.5f;
            var buttonsY = h - pad - UiMetrics.PrimaryHeight;
            if (!canBuy && !busy)
            {
                var close = UiButtons.Secondary(window, "Close", _unit);
                close.GetComponent<UiButtonFace>().Label.text = Line(OpsContent.ResultContinue);
                close.onClick.AddListener(CloseConfirm);
                Put((RectTransform)close.transform, pad + bw + 10f, buttonsY + UiMetrics.PrimaryHeight - UiMetrics.SecondaryHeight - UiMetrics.PrimaryEdge, bw, UiMetrics.SecondaryHeight);
                return;
            }

            var cancel = UiButtons.Secondary(window, "Cancel", _unit);
            cancel.GetComponent<UiButtonFace>().Label.text = Line(OpsContent.ShopCancel);
            if (busy)
                cancel.GetComponent<UiButtonFace>().Disable(null);
            cancel.onClick.AddListener(CloseConfirm);
            Put((RectTransform)cancel.transform, pad, buttonsY + UiMetrics.PrimaryHeight - UiMetrics.SecondaryHeight - UiMetrics.PrimaryEdge, bw, UiMetrics.SecondaryHeight);
            var buy = UiButtons.Primary(window, "Buy", _unit);
            buy.GetComponent<UiButtonFace>().Label.text = Line(OpsContent.FleetBuy);
            buy.onClick.AddListener(ConfirmPurchase);
            Put((RectTransform)buy.transform, pad + bw + 10f, buttonsY, bw, UiMetrics.PrimaryHeight);
            if (busy)
                buy.GetComponent<UiButtonFace>().Load(Line(MapShopPurchase.BusyKey));
        }

        RectTransform Overlay(string name, out RectTransform host)
        {
            var canvas = GetComponentInParent<Canvas>();
            host = canvas != null ? (RectTransform)canvas.rootCanvas.transform : (RectTransform)transform;
            var overlay = Node(host, name);
            Stretch(overlay);
            if (_windowPlace >= 0)
                overlay.SetSiblingIndex(_windowPlace);
            else
                overlay.SetAsLastSibling();
            // Everything is out of reach, but the top bar stays in sight: the balance is the point of a purchase.
            var blocker = OverlayWidgets.Image(overlay, "Blocker", Color.clear, false, true);
            Stretch((RectTransform)blocker.transform);
            var veil = OverlayWidgets.Image(overlay, "Veil", OverlayWidgets.PanelBackdrop, false, true);
            var cover = (RectTransform)veil.transform;
            Stretch(cover);
            var own = (RectTransform)transform.parent;
            var top = host.InverseTransformPoint(own.TransformPoint(new Vector3(0f, own.rect.yMax, 0f))).y;
            cover.offsetMax = new Vector2(0f, Mathf.Min(0f, top - host.rect.yMax));
            return overlay;
        }

        /// <summary>The purchase went through: the new truck's plate and the driver's name as the fleet has them, then "Find a job" or "See in fleet".</summary>
        void BuildReceipt(MapShopReceipt receipt)
        {
            _confirming = false;
            _receipt = Overlay("ShopReceipt", out var host);
            const float w = 340f;
            const float pad = 16f;
            const float gap = 10f;
            const float card = 142f;
            const float cardY = pad + 24f + 12f;
            const float h = cardY + card + 14f + UiMetrics.PrimaryHeight + pad;
            var window = UiGlass.Panel(_receipt, "Window", _unit, out var fill);
            fill.color = new Color(MapHudPalette.Ground.r, MapHudPalette.Ground.g, MapHudPalette.Ground.b, 1f);
            Put(window, (host.rect.width / _unit - w) * 0.5f, (host.rect.height / _unit - h) * 0.5f, w, h);

            // The check mark and the title as one line in the middle.
            var title = UiGlass.Label(window, "Title", UiType.PanelTitle, _unit);
            title.text = Line(receipt.WithTruck ? OpsContent.ShopBoughtTruck : OpsContent.ShopBoughtDriver);
            const float sign = UiMetrics.IconTitle + 8f;
            var most = w - pad * 2f - sign;
            Put(title.rectTransform, pad, pad, most, 24f);
            MapPackWidgets.FitLine(title, UiType.Body.Size, _unit);
            var titleW = Mathf.Min(most, MapTextFit.Width(title, title.text) / _unit + 1f);
            var titleX = (w - titleW - sign) * 0.5f;
            var mark = UiGlass.Icon(window, "Mark", UiIcons.Check, UiMetrics.IconTitle, MapHudPalette.Cyan, _unit);
            Put((RectTransform)mark.transform, titleX, pad + (24f - UiMetrics.IconTitle) * 0.5f, UiMetrics.IconTitle, UiMetrics.IconTitle);
            Put(title.rectTransform, titleX + sign, pad, titleW, 24f);

            // What came: the new truck under its plate, the new driver under the name.
            var x = pad;
            var cardW = receipt.WithTruck ? (w - pad * 2f - gap) * 0.5f : w - pad * 2f;
            if (receipt.WithTruck)
            {
                ReceiptCard(window, x, cardY, cardW, card, FleetPictures.Parked, OpsContent.FleetKindTruck, receipt.Plate, true, receipt.PlateCountry);
                x += cardW + gap;
            }

            ReceiptCard(window, x, cardY, cardW, card, FleetPictures.ShopDriver, OpsContent.FleetKindDriver, receipt.DriverName, false);

            var bw = (w - pad * 2f - 10f) * 0.5f;
            var buttonsY = h - pad - UiMetrics.PrimaryHeight;
            var see = UiButtons.Secondary(window, "SeeFleet", _unit);
            see.GetComponent<UiButtonFace>().Label.text = Line(OpsContent.ShopSeeFleet);
            see.onClick.AddListener(ShowBought);
            Put((RectTransform)see.transform, pad, buttonsY + UiMetrics.PrimaryHeight - UiMetrics.SecondaryHeight - UiMetrics.PrimaryEdge, bw, UiMetrics.SecondaryHeight);
            var job = UiButtons.Primary(window, "FindJob", _unit);
            job.GetComponent<UiButtonFace>().Label.text = Line(OpsContent.ShopFindJob);
            job.onClick.AddListener(FindJob);
            Put((RectTransform)job.transform, pad + bw + 10f, buttonsY, bw, UiMetrics.PrimaryHeight);
        }

        void ReceiptCard(RectTransform window, float x, float y, float w, float h, string picture, string labelKey, string value, bool truck, string country = "")
        {
            const float inset = 4f;
            const float pictureH = 78f;
            var card = UiGlass.Card(window, "Card", _unit, out _);
            Put(card, x, y, w, h);
            Scene(card, picture, inset, inset, w - inset * 2f, pictureH, UiMetrics.RadiusCard - inset * 0.5f);
            var label = UiGlass.Label(card, "Label", UiType.Label, _unit);
            label.color = MapHudPalette.InkSecondary;
            label.text = Line(labelKey);
            Put(label.rectTransform, 12f, inset + pictureH + 6f, w - 24f, 16f);
            // A fleet that could not be read leaves the name out; nothing is made up.
            var name = Title(card, truck && value.Length > 0, value.Length > 0 ? value : "\u2013", UiType.CardTitleStrong, RowPlateHeight + 2f, _unit, out var plate, out var nameW, country);
            const float nameY = inset + pictureH + 25f;
            if (plate != null)
            {
                Put(plate, 12f, nameY, nameW, RowPlateHeight + 2f);
                return;
            }

            Put(name.rectTransform, 12f, nameY, w - 24f, RowPlateHeight + 2f);
            MapPackWidgets.FitLine(name, UiType.MinPoints, _unit);
        }

        string ConfirmCopy(MapShopOffer offer)
        {
            try
            {
                return string.Format(LocaleService.CurrentCulture, Line(OpsContent.ShopConfirmBody), OfferName(offer), PriceCopy(offer));
            }
            catch (System.FormatException)
            {
                return OfferName(offer) + " \u2014 " + PriceCopy(offer);
            }
        }

        // ---------------------------------------------------------------- Shared

        /// <summary>The state block of the guide: 24 pt icon, a title, at most one button (Try again is secondary; a link otherwise).</summary>
        void StateBlock(float x, float y, float w, float h, string iconName, Color tint, string titleText, string action, bool secondary, UnityEngine.Events.UnityAction onAction, RectTransform parent = null)
        {
            var block = UiGlass.Card(parent != null ? parent : _content, "FleetState", _unit, out _);
            Put(block, x, y, w, h);
            var total = UiMetrics.IconTitle + 10f + 20f + (action.Length > 0 ? 12f + UiMetrics.SecondaryHeight : 0f);
            var top = Mathf.Max(6f, (h - total) * 0.5f);
            var icon = UiGlass.Icon(block, "Icon", iconName, UiMetrics.IconTitle, tint, _unit);
            Put((RectTransform)icon.transform, (w - UiMetrics.IconTitle) * 0.5f, top, UiMetrics.IconTitle, UiMetrics.IconTitle);
            var title = UiGlass.Label(block, "Title", UiType.CardTitleStrong, _unit);
            title.alignment = TextAnchor.MiddleCenter;
            title.text = titleText;
            Put(title.rectTransform, 8f, top + UiMetrics.IconTitle + 10f, Mathf.Max(8f, w - 16f), 20f);
            MapManagementLayout.ClipLabel(title);
            if (action.Length == 0)
                return;

            var button = secondary ? UiButtons.Secondary(block, "Action", _unit) : UiButtons.Link(block, "Action", _unit);
            var face = button.GetComponent<UiButtonFace>();
            face.Label.text = action;
            if (onAction != null)
                button.onClick.AddListener(onAction);
            var bw = Mathf.Min(w - 16f, Mathf.Max(150f, face.Label.preferredWidth / _unit + 32f));
            Put((RectTransform)button.transform, (w - bw) * 0.5f, top + UiMetrics.IconTitle + 42f, bw, secondary ? UiMetrics.SecondaryHeight : 22f);
        }

        string EffectiveSelection(MapFleetSnapshot fleet)
        {
            if (fleet.Assets == null || fleet.Status != MapFleetStatus.Ready)
                return "";
            var kind = KindOf(_tab);
            if (fleet.TryGet(fleet.SelectedId, out var chosen) && KindForTab(chosen.Kind) == kind)
                return chosen.AssetId;
            return FirstOf(fleet, kind);
        }

        static string FirstOf(MapFleetSnapshot fleet, MapFleetKind kind)
        {
            if (fleet.Assets == null)
                return "";
            for (var i = 0; i < fleet.Assets.Length; i++)
            {
                if (KindForTab(fleet.Assets[i].Kind) == kind)
                    return fleet.Assets[i].AssetId;
            }

            return "";
        }

        static int Count(MapFleetSnapshot fleet, MapFleetKind kind)
        {
            if (fleet.Assets == null)
                return 0;
            var n = 0;
            for (var i = 0; i < fleet.Assets.Length; i++)
            {
                if (KindForTab(fleet.Assets[i].Kind) == kind)
                    n++;
            }

            return n;
        }

        /// <summary>Drivers and trailers have their tabs; trucks and anything the client does not know go under Trucks.</summary>
        static MapFleetKind KindForTab(MapFleetKind kind)
        {
            return kind == MapFleetKind.Driver || kind == MapFleetKind.Trailer ? kind : MapFleetKind.Truck;
        }

        static MapFleetKind KindOf(Tab tab)
        {
            return tab == Tab.Drivers ? MapFleetKind.Driver : tab == Tab.Trailers ? MapFleetKind.Trailer : MapFleetKind.Truck;
        }

        static Tab TabOf(MapFleetKind kind)
        {
            return kind == MapFleetKind.Driver ? Tab.Drivers : kind == MapFleetKind.Trailer ? Tab.Trailers : Tab.Trucks;
        }

        static string KindIcon(MapFleetKind kind)
        {
            return kind == MapFleetKind.Driver ? UiIcons.Staff : kind == MapFleetKind.Trailer ? UiIcons.Trailer : UiIcons.Truck;
        }

        string EmptyTabCopy(MapFleetKind kind)
        {
            return kind == MapFleetKind.Trailer ? Line(OpsContent.FleetEmptyTrailers) : Line(OpsContent.FleetEmpty);
        }

        string StatusCopy(MapFleetSnapshot snapshot)
        {
            switch (snapshot.Status)
            {
                case MapFleetStatus.Loading:
                    return Line(OpsContent.FleetLoading);
                case MapFleetStatus.Error:
                    return Line(OpsContent.ReadErrorKey(MapFleetStateRead.RateLimited, OpsContent.FleetError));
                case MapFleetStatus.Empty:
                    return Line(OpsContent.FleetEmpty);
                case MapFleetStatus.Ready:
                    return Line(OpsContent.FleetReady);
                default:
                    return Line(OpsContent.BodyFleet);
            }
        }

        /// <summary>The duty, then the city when one is on file: "Idle · Ankara".</summary>
        string RowMeta(MapFleetAsset asset, MapFleetDuty duty)
        {
            var text = DutyCopy(asset, duty);
            if (asset.HasKnownCity)
            {
                var city = CityCopy(asset.LocationCityId);
                if (city.Length > 0)
                    text += " \u00b7 " + city;
            }

            return text;
        }

        /// <summary>The backend's plate or driver name; else the kind and its number among its kind ("Truck 2").</summary>
        static string NameCopy(MapFleetSnapshot snapshot, MapFleetAsset asset)
        {
            if (!string.IsNullOrEmpty(asset.Identity))
                return asset.Identity;
            var kind = KindCopy(asset.Kind);
            var number = MapFleetDuties.Number(snapshot, asset);
            return number > 0 ? kind + " " + number.ToString("N0", LocaleService.CurrentCulture) : kind;
        }

        static string PartnerName(MapFleetSnapshot fleet, MapFleetAsset asset, MapFleetKind kind, string noneKey)
        {
            return MapFleetDuties.TryPartner(fleet, asset, kind, out var partner) || MapFleetDuties.TryOwn(fleet, asset, kind, out partner)
                ? NameCopy(fleet, partner)
                : Line(noneKey);
        }

        static string LocationCopy(MapFleetAsset asset)
        {
            if (asset.HasKnownCity)
            {
                var city = CityCopy(asset.LocationCityId);
                if (city.Length > 0)
                    return city;
            }

            return asset.HasGps ? Line(OpsContent.FleetLocationGps) : Line(OpsContent.FleetLocationUnknown);
        }

        static string RouteCopy(MapRoadDeliveryItem delivery)
        {
            return CityOrUnknown(delivery.OriginCityId, OpsContent.JobsOriginUnknown) + "  \u203a  " + CityOrUnknown(delivery.DestinationCityId, OpsContent.JobsDestinationUnknown);
        }

        static string CityOrUnknown(string cityId, string unknownKey)
        {
            var city = MapCities.TryGet(cityId, out _) ? CityCopy(cityId) : "";
            return city.Length > 0 ? city : Line(unknownKey);
        }

        static string CityCopy(string cityId)
        {
            var key = MapContent.CityKey(cityId);
            var text = LineIn(MapContent.Table, key);
            return text == key ? "" : text;
        }

        /// <summary>The backend said the truck is there: the same word and colour as on the Jobs screen, where its pay waits.</summary>
        internal static bool Arrived(MapFleetDuty duty, MapRoadDeliveryItem delivery)
        {
            return duty == MapFleetDuty.OnDelivery && (delivery.ArrivalReady || MapDeliveryClaim.IsArrived(delivery.DeliveryId));
        }

        static string DutyCopy(MapFleetAsset asset, MapFleetDuty duty)
        {
            switch (duty)
            {
                case MapFleetDuty.OnDelivery:
                    return Line(OpsContent.FleetDutyOnDelivery);
                case MapFleetDuty.Active:
                    return Line(OpsContent.FleetDutyActive);
                case MapFleetDuty.Maintenance:
                    // Owner decision 4 (18 Dec): the backend's out_of_service reads "Out of service" for every kind.
                    return Line(OpsContent.FleetOutOfService);
                case MapFleetDuty.Idle:
                    return Line(OpsContent.FleetDutyIdle);
                default:
                    return Line(OpsContent.FleetUnknown);
            }
        }

        static Color DutyColor(MapFleetDuty duty)
        {
            switch (duty)
            {
                case MapFleetDuty.OnDelivery:
                    return MapHudPalette.Cyan;
                case MapFleetDuty.Active:
                    return MapHudPalette.CyanLine;
                case MapFleetDuty.Maintenance:
                    return MapHudPalette.Warn;
                default:
                    return MapHudPalette.InkMuted;
            }
        }

        static string KindCopy(MapFleetKind kind)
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

        static string OfferName(MapShopOffer offer)
        {
            if (offer.WithDriver)
                return Line(OpsContent.ShopTruckDriver);
            return KindCopy(offer.Kind);
        }

        /// <summary>The next truck comes as a gift (FLEET_CONTRACT "İkinci tır hediyesi"): the shop names its level instead of a price.</summary>
        static bool IsGift(MapShopOffer offer) => offer.WithDriver && TeamGift.ComingLevel > 0;

        /// <summary>The offer has a level tag in its button's place.</summary>
        static bool Locked(MapShopOffer offer) => offer.LevelLocked || IsGift(offer);

        static string PriceCopy(MapShopOffer offer)
        {
            if (IsGift(offer))
                return "";
            return MapJobsMoney.TryFormatWhole(offer.Price, offer.Currency, offer.Scale, LocaleService.CurrentCulture, out var text) ? text : "";
        }

        static string Format(string key, int value)
        {
            try
            {
                return string.Format(LocaleService.CurrentCulture, Line(key), value.ToString("N0", LocaleService.CurrentCulture));
            }
            catch (System.FormatException)
            {
                return value.ToString(CultureInfo.InvariantCulture);
            }
        }

        static string Line(string key)
        {
            return LineIn(OpsContent.Table, key);
        }

        static string LineIn(string tableName, string key)
        {
            var database = UnityEngine.Localization.Settings.LocalizationSettings.StringDatabase;
            if (database == null)
                return key;

            var locale = UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale;
            var table = locale != null ? database.GetTable(tableName, locale) as UnityEngine.Localization.Tables.StringTable : null;
            var entry = table != null ? table.GetEntry(key) : null;
            var text = entry != null ? entry.GetLocalizedString() : "";
            return string.IsNullOrWhiteSpace(text) ? key : text;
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

        /// <summary>The area a button takes touches on: its 44 pt hit area when it has one, else itself.</summary>
        static RectTransform TouchArea(Button button)
        {
            var face = button.GetComponent<UiButtonFace>();
            if (face != null && face.Hit != null && face.Hit.rect.height > ((RectTransform)button.transform).rect.height)
                return face.Hit;
            return (RectTransform)button.transform;
        }

        static RectTransform Node(Transform parent, string name)
        {
            return OverlayWidgets.Node(parent, name);
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        static Rect WorldRect(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        /// <summary>Places <paramref name="rect"/> at a top-left point inside its parent, in design points.</summary>
        void Put(RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x * _unit, -y * _unit);
            rect.sizeDelta = new Vector2(w * _unit, h * _unit);
        }

        /// <summary>Like <see cref="Put"/>, in canvas units (y downward from the parent's top).</summary>
        static void PutCanvas(RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
        }

        /// <summary>A fixed-size item from the left of a stretched row (cards fill the list's width).</summary>
        void PutLeft(RectTransform rect, float x, float y, float w, float h)
        {
            Put(rect, x, y, w, h);
        }

        /// <summary>A text that runs from <paramref name="x"/> to <paramref name="right"/> points short of the parent's right edge.</summary>
        void PutRow(RectTransform rect, float x, float y, float right, float h)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x * _unit, -y * _unit);
            rect.sizeDelta = new Vector2(-(x + right) * _unit, h * _unit);
        }
    }
}
