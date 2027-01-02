using System;
using System.Collections.Generic;
using System.Text;
using LogistiCore.Backend;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// The big Jobs screen, starting from the trucks (owner, 26 Dec). Left, every truck and what it is doing: free, on
    /// the road with its countdown, arrived with its reward. Right, the desk of the chosen truck: the jobs it can take
    /// as postcards of their cities, the road under the chosen one, the driver, and one button that sends it off
    /// (<see cref="MapJobsDeparture"/>). When a truck leaves, its postcard flies to it and the next free truck comes to
    /// the desk. A truck on the road shows the job detail the screen always had, beside the same list.
    /// <para>
    /// Presentation only: which truck can take which job is the backend's <c>eligibleAssets</c>, every amount and time
    /// is the option's own, and the chosen job and route live where they always did (the jobs store,
    /// <see cref="MapDispatch"/>).
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapJobsBoard : MonoBehaviour
    {
        public const string ObjectName = "JobsBoard";

        internal const float DeskGap = 10f;
        const float LeftShare = 0.27f;
        const float LeftMin = 196f;
        const float LeftMax = 260f;
        const float Pad = 8f;
        const float Gap = 6f;
        const float TruckLow = 50f;
        const float TruckHigh = 66f;
        const float TruckLeast = 46f;
        const float ClaimRow = UiMetrics.PrimaryHeight + 3f;
        const float QuietRow = 40f;
        const float Inset = 5f;
        const float CardMin = 104f;
        const float CardMax = 200f;
        const float CardsMinHeight = 66f;
        const float CardsMaxHeight = 230f;
        const float Pointer = 12f;
        const float FactRow = 17f;
        const float FlySeconds = 0.46f;

        /// <summary>The most one frame moves the flight on: a long frame (the desk is drawn anew as the truck leaves) slows it, it does not jump.</summary>
        const float FlyStep = 0.05f;
        const float GlowSeconds = 0.5f;

        static readonly Color Unchosen = new Color(0.74f, 0.77f, 0.82f, 1f);
        static readonly Color Chosen = Color.Lerp(MapHudPalette.CardGlass, MapHudPalette.Cyan, 0.10f);
        static readonly UiTextStyle Small = new UiTextStyle(12f, 15f, false, MapHudPalette.InkSecondary);
        static readonly UiTextStyle SmallStrong = new UiTextStyle(12f, 15f, true, MapHudPalette.Ink);
        static readonly UiTextStyle Plate = new UiTextStyle(13f, 16f, true, MapHudPalette.Ink);
        static readonly UiTextStyle CityText = new UiTextStyle(15f, 18f, true, MapHudPalette.Ink);
        static readonly UiTextStyle Pay = new UiTextStyle(14f, 17f, true, MapHudPalette.Amber);
        static readonly UiTextStyle Value = new UiTextStyle(14f, 17f, true, MapHudPalette.Ink);
        static readonly UiTextStyle Kind = new UiTextStyle(13f, 16f, false, MapHudPalette.InkSecondary);
        static readonly UiTextStyle Head = new UiTextStyle(17f, 21f, true, MapHudPalette.Ink);

        /// <summary>A truck as the list shows it.</summary>
        internal struct TruckRow
        {
            public MapFleetAsset Asset;
            public MapFleetDuty Duty;
            public MapRoadDeliveryItem Delivery;
            public bool Arrived;
            public bool Leaving;
            public int Jobs;
            public string Waiting;
            public bool Idle => Duty == MapFleetDuty.Idle && !Leaving;
        }

        sealed class TruckCard
        {
            public string Id;
            public RectTransform Root;
            public Image Fill;
            public Image Line;
            public Text State;
            public string Said;
            public RectTransform Done;
            public Button Claim;
            public float Top;
            public float Height;
        }

        sealed class JobCard
        {
            public string Id;
            public string City;
            public RectTransform Root;
            public RawImage Picture;
            public Vector2 Box;
            public Image Line;
            public Text Name;
            public Text Pay;
            public Button Button;
        }

        MapJobsView _view;
        float _unit = 1f;
        float _w;
        float _h;
        float _band;
        float _left;
        float _truckH = TruckLow;
        readonly List<int> _asking = new List<int>();
        float _titleRight;
        float _bandRight;
        bool _shown;
        bool _detail;
        bool _picked;
        bool _driversOpen;
        string _truckId = "";
        string _seen = "";

        /// <summary>The job that left last. A read may put the store's choice back on it; the desk has moved on.</summary>
        string _gone = "";
        string _honored = "";
        string _driverFor = "";
        string _driverPick = "";
        string _wish = "";
        string _loose = "";
        bool _turned;

        readonly List<TruckRow> _trucks = new List<TruckRow>();
        readonly List<MapJobsItem> _jobs = new List<MapJobsItem>();
        readonly List<TruckCard> _truckCards = new List<TruckCard>();
        readonly List<JobCard> _jobCards = new List<JobCard>();
        readonly List<Button> _routeButtons = new List<Button>();
        readonly List<Button> _driverButtons = new List<Button>();
        readonly List<string> _driverIds = new List<string>();
        readonly List<string> _facts = new List<string>();
        readonly StringBuilder _key = new StringBuilder(256);

        RectTransform _listBox;
        RectTransform _listContent;
        ScrollRect _listScroll;
        RectTransform _listFoot;
        RectTransform _truckPointer;
        RectTransform _desk;
        RectTransform _deskHead;
        RectTransform _cardsBox;
        RectTransform _cardsContent;
        ScrollRect _cardsScroll;
        RectTransform _cardPointer;
        RectTransform _road;
        RectTransform _rest;
        RectTransform _drivers;
        RectTransform _toast;
        RectTransform _fly;
        RawImage _flyPicture;
        Button _history;
        Button _depart;
        Button _driver;
        Button _origin;
        Button _destination;
        Button _buy;
        Button _demo;
        Text _headName;
        Text _headFacts;
        Text _restTitle;
        Text _restBody;
        Text _toastText;
        string _trucksKey = "";
        string _cardsKey = "";
        string _roadKey = "";
        string _headKey = "";
        string _restKey = "";
        string _listChosen = "";
        string _cardShown = "";
        float _cardsHeight;
        float _roadTop;
        float _actionTop;
        float _poll;
        float _demoPoll;
        long _clockBucket;
        int _picturesOpen;
        float _flyAt = -1f;
        string _flyTo = "";
        string _kept = "";
        bool _coming;
        int _player;
        Rect _flyFrom;
        float _glowAt = -1f;
        string _glowOn = "";
        FacilityEffectsSettings _effects;
        internal static FacilityEffectsQuality? EffectsForTests;

        // ---------------------------------------------------------------- What tests and the view read

        internal bool Shown => _shown;

        /// <summary>The right side is the job detail (a truck on the road, or an offer no free truck can take).</summary>
        internal bool DetailShown => _shown && _detail;
        internal bool DeskShown => _shown && !_detail;
        internal string TruckId => _truckId;
        internal string JobId => _shown && !_detail && _jobs.Count > 0 ? _kept : "";

        /// <summary>The player chose the job by hand since the screen opened (the first-job guide waits for it).</summary>
        internal bool Picked => _picked;
        internal IReadOnlyList<TruckRow> Trucks => _trucks;
        internal IReadOnlyList<MapJobsItem> JobsShown => _jobs;
        internal IReadOnlyList<string> Facts => _facts;
        internal string DriverId => _shown && !_detail ? DriverNow() : "";
        internal Button DepartButton => _depart;
        internal Button DriverButton => _driver;
        internal Button HistoryButton => _history;
        internal Button OriginButton => _origin;
        internal Button DestinationButton => _destination;
        internal Button BuyButton => _buy;
        internal int TruckCardCount => _truckCards.Count;
        internal RectTransform TruckRect(int index) => index >= 0 && index < _truckCards.Count ? _truckCards[index].Root : null;
        internal string TruckStateText(int index) => index >= 0 && index < _truckCards.Count ? _truckCards[index].State.text : "";
        internal Button ClaimButton(int index) => index >= 0 && index < _truckCards.Count ? _truckCards[index].Claim : null;
        internal int JobCardCount => _shown && !_detail && _jobs.Count > 0 ? _jobCards.Count : 0;
        internal RectTransform JobRect(int index) => index >= 0 && index < _jobCards.Count ? _jobCards[index].Root : null;
        internal string JobCityText(int index) => index >= 0 && index < _jobCards.Count ? _jobCards[index].Name.text : "";
        internal string JobPayText(int index) => index >= 0 && index < _jobCards.Count ? _jobCards[index].Pay.text : "";
        internal int RouteCount => _routeButtons.Count;
        internal Button RouteButton(int index) => index >= 0 && index < _routeButtons.Count ? _routeButtons[index] : null;
        internal bool DriversOpen => _driversOpen;
        internal IReadOnlyList<Button> DriverChoices => _driverButtons;
        internal string DepartText => _depart != null ? _depart.GetComponent<UiButtonFace>().Label.text : "";
        internal string HeadText => _headName != null ? _headName.text : "";
        internal string HeadFactsText => _headFacts != null ? _headFacts.text : "";
        internal string MessageText => _toast != null && _toast.gameObject.activeSelf ? _toastText.text : "";
        internal string RestTitleText => _rest != null && _rest.gameObject.activeSelf ? _restTitle.text : "";
        internal string RestBodyText => _rest != null && _rest.gameObject.activeSelf ? _restBody.text : "";
        internal bool Flying => _flyAt >= 0f;
        internal RectTransform FlightRect => _fly;
        internal Texture JobPicture(int index) => index >= 0 && index < _jobCards.Count ? _jobCards[index].Picture.texture : null;

        // ---------------------------------------------------------------- Life

        internal static MapJobsBoard Attach(MapJobsView view)
        {
            var node = OverlayWidgets.Node(view.transform, ObjectName);
            var board = node.gameObject.AddComponent<MapJobsBoard>();
            board._view = view;
            OverlayWidgets.Stretch(node);
            return board;
        }

        /// <summary>The trucks' column in points for a screen <paramref name="width"/> points wide.</summary>
        internal static float LeftPoints(float width)
        {
            return Mathf.Clamp(Mathf.Round(width * LeftShare), LeftMin, LeftMax);
        }

        /// <summary>A read is on its way: a store that is being read again says so and holds nothing until it ends.</summary>
        internal static bool Reading()
        {
            return MapDispatch.Jobs.Status == MapJobsStatus.Loading || MapDispatch.Fleet.Status == MapFleetStatus.Loading
                || MapDispatch.Road.Status == MapRoadDeliveryStatus.Loading;
        }

        /// <summary>Nothing to start from yet, but the read that brings it is on its way.</summary>
        internal static bool Coming()
        {
            var jobs = MapDispatch.Jobs.Status;
            var fleet = MapDispatch.Fleet.Status;
            return (jobs == MapJobsStatus.Loading || fleet == MapFleetStatus.Loading)
                && (jobs == MapJobsStatus.Loading || jobs == MapJobsStatus.Ready || jobs == MapJobsStatus.Empty)
                && (fleet == MapFleetStatus.Loading || fleet == MapFleetStatus.Ready);
        }

        /// <summary>
        /// True while the desk stays exactly as it is: it is filled, the same player's, and a read is on its way. The
        /// next answer draws it again, on the same truck and the same job.
        /// </summary>
        internal bool Stays => _shown && !_coming && _trucks.Count > 0 && _player == MapJobsDeparture.Player && Reading();

        /// <summary>True when there is a list to start from: the jobs and the fleet were read and the player has a truck.</summary>
        internal static bool Possible()
        {
            var status = MapDispatch.Jobs.Status;
            if (status != MapJobsStatus.Ready && status != MapJobsStatus.Empty)
                return false;
            var fleet = MapDispatch.Fleet;
            if (fleet.Status != MapFleetStatus.Ready || fleet.Assets == null)
                return false;
            for (var i = 0; i < fleet.Assets.Length; i++)
            {
                if (fleet.Assets[i].Kind == MapFleetKind.Truck)
                    return true;
            }

            return false;
        }

        void OnEnable()
        {
            Listen();
        }

        void Listen()
        {
            MapJobsDeparture.Changed -= OnDeparture;
            MapJobsDeparture.Changed += OnDeparture;
            MapJobsDeparture.Left -= OnLeft;
            MapJobsDeparture.Left += OnLeft;
        }

        void OnDisable()
        {
            MapJobsDeparture.Changed -= OnDeparture;
            MapJobsDeparture.Left -= OnLeft;
            _driversOpen = false;
            _picked = false;
            _loose = "";
            _glowAt = -1f;
            EndFlight();
        }

        /// <summary>The city panel or a list row asks for a job: the desk turns to it even if it was the last one shown.</summary>
        internal void Want()
        {
            _seen = "";
            _gone = "";
        }

        internal void Hide()
        {
            _shown = false;
            _detail = false;
            if (gameObject.activeSelf)
                gameObject.SetActive(false);
        }

        void OnDeparture()
        {
            if (this != null && _shown && gameObject.activeInHierarchy && _view != null)
                _view.Refresh();
        }

        /// <summary>The truck left: the postcard flies to it and the next free truck comes to the desk.</summary>
        internal void OnLeft(string contractId, string truckId)
        {
            if (this == null || !_shown || !gameObject.activeInHierarchy || _view == null)
                return;
            _picked = false;
            _driversOpen = false;
            // The server's answer starts a new read, and a store that is being read holds nothing: the rows of the last
            // look are the ones to choose from.
            if (!Reading())
                Collect();
            _truckId = NextFree(truckId);
            _loose = "";
            _gone = contractId ?? "";
            _seen = MapDispatch.Jobs.SelectedId;
            Fly(truckId);
            // The truck's card says it from here on.
            MapDispatch.Dismiss();
            _view.Refresh();
        }

        /// <summary>The free truck after <paramref name="truckId"/> that has a job to take, else any free one, else the same.</summary>
        string NextFree(string truckId)
        {
            var from = Mathf.Max(0, _trucks.FindIndex(row => row.Asset.AssetId == truckId));
            for (var pass = 0; pass < 2; pass++)
            {
                for (var i = 1; i <= _trucks.Count; i++)
                {
                    var row = _trucks[(from + i) % _trucks.Count];
                    if (row.Asset.AssetId != truckId && row.Idle && (pass == 1 || row.Jobs > 0))
                        return row.Asset.AssetId;
                }
            }

            return truckId;
        }

        // ---------------------------------------------------------------- What is chosen

        /// <summary>Reads the fleet, the jobs and the road; settles which truck and which job the desk is on.</summary>
        internal void Sync()
        {
            _shown = true;
            if (!gameObject.activeSelf)
                gameObject.SetActive(true);
            // Outside play mode nobody calls OnEnable.
            if (!Application.isPlaying)
                Listen();
            _player = MapJobsDeparture.Player;
            _coming = !Possible();
            if (_coming)
            {
                _trucks.Clear();
                _jobs.Clear();
                _detail = false;
                _driversOpen = false;
                return;
            }

            MapJobsDeparture.Tidy();
            Collect();
            var jobs = MapDispatch.Jobs;
            if (_gone.Length > 0 && jobs.SelectedId == _gone)
                _seen = _gone;
            if (_wish.Length > 0)
                Grant(_wish);
            else if (jobs.SelectedId.Length > 0 && (jobs.SelectedId != _seen || jobs.SelectedId == _loose))
                _loose = Adopt(jobs.SelectedId) ? "" : jobs.SelectedId;
            else if (_loose.Length > 0 && !Reselect(_loose))
                _loose = "";
            _wish = "";
            var bought = MapJobsEquipmentSelection.PreferredTruck;
            if (bought.Length == 0)
                _honored = "";
            else if (bought != _honored && TryRow(bought, out var fresh) && fresh.Idle)
            {
                _honored = bought;
                _truckId = bought;
                _driverFor = "";
            }

            if (!TryRow(_truckId, out var truck))
            {
                _truckId = FirstTruck();
                TryRow(_truckId, out truck);
            }

            JobsFor(truck, _jobs);
            // An offer no free truck can take now (it came from the city panel): its own detail, as it always was.
            _detail = _loose.Length > 0;
            if (_detail)
            {
                _jobs.Clear();
                return;
            }

            if (truck.Duty == MapFleetDuty.OnDelivery)
            {
                _jobs.Clear();
                _detail = jobs.TryGet(truck.Delivery.ContractId, out _);
                Choose(_detail ? truck.Delivery.ContractId : "");
                return;
            }

            if (!truck.Idle)
            {
                _jobs.Clear();
                Choose("");
                return;
            }

            // The job stays while the player looks from truck to truck, unless this one has a job that has not left.
            // A read that ended has forgotten the choice; the desk has not.
            var chosen = Holds(_jobs, jobs.SelectedId) ? jobs.SelectedId : _kept;
            var first = _turned && _jobs.Count > 0 && _jobs[0].ContractStatus == MapJobContractStatus.Accepted;
            _turned = false;
            Choose(_jobs.Count == 0 ? "" : !first && Holds(_jobs, chosen) ? chosen : _jobs[0].ContractId);
        }

        /// <summary>A job chosen elsewhere (the city panel, the arrival strip): its truck, or a free one that can take it.</summary>
        bool Adopt(string contractId)
        {
            _seen = contractId;
            if (!MapDispatch.Jobs.TryGet(contractId, out var item))
                return true;
            for (var i = 0; i < _trucks.Count; i++)
            {
                if (_trucks[i].Duty == MapFleetDuty.OnDelivery && _trucks[i].Delivery.ContractId == contractId)
                {
                    _truckId = _trucks[i].Asset.AssetId;
                    return true;
                }
            }

            if (!Takeable(item))
                return item.DeliveryStatus != MapJobDeliveryStatus.Active;
            _picked = true;
            if (TryRow(_truckId, out var now) && now.Idle && Fits(item, _truckId))
                return true;
            for (var i = 0; i < _trucks.Count; i++)
            {
                if (!_trucks[i].Idle || !Fits(item, _trucks[i].Asset.AssetId))
                    continue;
                _truckId = _trucks[i].Asset.AssetId;
                return true;
            }

            return false;
        }

        /// <summary>"The waiting rewards" or "new offers" was asked for (<see cref="MapCommandShell.OpenJobs"/>): a truck that shows it.</summary>
        internal void Wish(MapJobCategory category)
        {
            _wish = category == MapJobCategory.Active ? "active" : "free";
        }

        void Grant(string wish)
        {
            _loose = "";
            if (TryRow(_truckId, out var now) && (wish == "active" ? now.Arrived : now.Idle))
                return;
            var index = wish == "active" ? _trucks.FindIndex(row => row.Arrived) : _trucks.FindIndex(row => row.Idle && row.Jobs > 0);
            if (index < 0)
                index = wish == "active" ? _trucks.FindIndex(row => row.Duty == MapFleetDuty.OnDelivery) : _trucks.FindIndex(row => row.Idle);
            if (index >= 0)
                _truckId = _trucks[index].Asset.AssetId;
        }

        string FirstTruck()
        {
            var index = _trucks.FindIndex(row => row.Idle && row.Jobs > 0);
            if (index < 0)
                index = _trucks.FindIndex(row => row.Idle);
            if (index < 0)
                index = _trucks.FindIndex(row => row.Arrived);
            return _trucks.Count == 0 ? "" : _trucks[Mathf.Max(0, index)].Asset.AssetId;
        }

        bool Reselect(string contractId)
        {
            if (!MapDispatch.Jobs.TryGet(contractId, out _))
                return false;
            Choose(contractId);
            return true;
        }

        void Choose(string contractId)
        {
            _seen = contractId;
            _kept = contractId;
            if (MapDispatch.Jobs.SelectedId != contractId)
                _view.SelectQuietly(contractId);
        }

        void Collect()
        {
            _trucks.Clear();
            var fleet = MapDispatch.Fleet;
            var road = MapDispatch.Road;
            for (var i = 0; fleet.Assets != null && i < fleet.Assets.Length; i++)
            {
                var asset = fleet.Assets[i];
                if (asset.Kind != MapFleetKind.Truck)
                    continue;
                var row = new TruckRow { Asset = asset, Waiting = "" };
                row.Duty = MapFleetDuties.Of(fleet, asset, road, out row.Delivery);
                row.Arrived = row.Duty == MapFleetDuty.OnDelivery && MapDeliveryClaim.IsArrived(row.Delivery.DeliveryId);
                row.Leaving = row.Duty != MapFleetDuty.OnDelivery && MapJobsDeparture.IsLeaving(asset.AssetId);
                if (row.Idle)
                {
                    row.Waiting = MapJobsDeparture.WaitingFor(asset.AssetId);
                    row.Jobs = JobsFor(row, null);
                }

                _trucks.Add(row);
            }
        }

        bool TryRow(string truckId, out TruckRow row)
        {
            for (var i = 0; i < _trucks.Count; i++)
            {
                if (_trucks[i].Asset.AssetId != truckId)
                    continue;
                row = _trucks[i];
                return true;
            }

            row = default;
            return false;
        }

        static bool Holds(List<MapJobsItem> jobs, string contractId)
        {
            for (var i = 0; i < jobs.Count; i++)
            {
                if (jobs[i].ContractId == contractId)
                    return true;
            }

            return false;
        }

        /// <summary>The jobs this truck can take now, the ones already accepted first; returns how many.</summary>
        static int JobsFor(TruckRow truck, List<MapJobsItem> into)
        {
            if (into != null)
                into.Clear();
            var items = MapDispatch.Jobs.Items;
            var count = 0;
            for (var pass = 0; pass < 2; pass++)
            {
                var status = pass == 0 ? MapJobContractStatus.Accepted : MapJobContractStatus.Offered;
                for (var i = 0; items != null && i < items.Length; i++)
                {
                    if (items[i].ContractStatus != status || !Takeable(items[i]) || !Fits(items[i], truck.Asset.AssetId))
                        continue;
                    count++;
                    if (into != null)
                        into.Add(items[i]);
                }
            }

            return count;
        }

        static bool Takeable(MapJobsItem item)
        {
            if (item.Expired || item.DeliveryStatus != MapJobDeliveryStatus.None || MapJobsDeparture.HasLeft(item.ContractId))
                return false;
            if (item.ContractStatus == MapJobContractStatus.Accepted)
                return true;
            return item.ContractStatus == MapJobContractStatus.Offered
                && !(MapCountdownCopy.TryUtc(item.ExpiresAt, out var ends) && ClientServerClock.Until(ends) <= TimeSpan.Zero);
        }

        /// <summary>The backend's word on whether the truck can take the job; without one the job is shown and the backend decides.</summary>
        static bool Fits(MapJobsItem item, string truckId)
        {
            return !item.EligiblePresent || item.IsEligible(MapFleetKind.Truck, truckId);
        }

        // ---------------------------------------------------------------- Taps

        internal bool PickTruck(string truckId)
        {
            if (!TryRow(truckId, out _) || MapJobsDeparture.Busy)
                return false;
            _turned = truckId != _truckId;
            _truckId = truckId;
            _loose = "";
            _gone = "";
            _driversOpen = false;
            _seen = MapDispatch.Jobs.SelectedId;
            MapJobsDeparture.Dismiss();
            _view.Refresh();
            return true;
        }

        internal bool PickJob(string contractId)
        {
            if (!Holds(_jobs, contractId) || MapJobsDeparture.Busy)
                return false;
            _picked = true;
            _driversOpen = false;
            Choose(contractId);
            MapJobsDeparture.Dismiss();
            _view.Refresh();
            return true;
        }

        internal bool PickRoute(int index)
        {
            if (!TryJob(out var item) || index < 0 || index >= item.RouteOptions.Length || MapJobsDeparture.Busy)
                return false;
            _driversOpen = false;
            MapJobsDeparture.Dismiss();
            // MapDispatch tells the view, which draws the road part again.
            return MapDispatch.ChooseRoute(item.ContractId, item.RouteOptions[index].RouteId);
        }

        internal void ToggleDrivers()
        {
            if (MapJobsDeparture.Busy)
                return;
            _driversOpen = !_driversOpen;
            _view.Refresh();
        }

        internal bool PickDriver(string driverId)
        {
            if (!TryJob(out var item) || !CanDrive(item, driverId))
                return false;
            _driverFor = _truckId;
            _driverPick = driverId;
            _driversOpen = false;
            MapJobsDeparture.Dismiss();
            _view.Refresh();
            return true;
        }

        /// <summary>The one button: this truck, this job, this road, this driver.</summary>
        internal bool Depart()
        {
            if (_detail || !TryJob(out var item) || !TryRow(_truckId, out var truck) || !truck.Idle)
                return false;
            _driversOpen = false;
            Remember(item);
            var sent = MapJobsDeparture.TryGo(item.ContractId, _truckId, DriverNow());
            _view.Refresh();
            return sent;
        }

        internal void Claim(string deliveryId)
        {
            MapDeliveryClaim.TryClaim(deliveryId);
            _view.Refresh();
        }

        void OpenShop()
        {
            var shell = GetComponentInParent<MapCommandShell>();
            if (shell != null)
                shell.OpenTruckShop();
        }

        bool TryJob(out MapJobsItem item)
        {
            for (var i = 0; i < _jobs.Count; i++)
            {
                if (_jobs[i].ContractId != _kept)
                    continue;
                item = _jobs[i];
                return true;
            }

            item = default;
            return false;
        }

        // ---------------------------------------------------------------- The driver

        /// <summary>
        /// The player's pick for this truck, else the driver just hired, else the one who came with it, else the first free one
        /// the job takes, those of other free trucks last.
        /// </summary>
        string DriverNow()
        {
            if (!TryJob(out var item))
                return "";
            if (_driverFor == _truckId && CanDrive(item, _driverPick))
                return _driverPick;
            if (CanDrive(item, MapJobsEquipmentSelection.PreferredDriver))
                return MapJobsEquipmentSelection.PreferredDriver;
            var fleet = MapDispatch.Fleet;
            var own = MapFleetDuties.OwnDriver(fleet, _truckId);
            if (CanDrive(item, own))
                return own;
            var spare = "";
            for (var i = 0; fleet.Assets != null && i < fleet.Assets.Length; i++)
            {
                var id = fleet.Assets[i].AssetId;
                if (!CanDrive(item, id))
                    continue;
                if (!MapFleetDuties.BelongsToFreeTruck(fleet, id))
                    return id;
                if (spare.Length == 0)
                    spare = id;
            }

            return spare;
        }

        static bool CanDrive(MapJobsItem item, string driverId)
        {
            if (string.IsNullOrEmpty(driverId) || !MapDispatch.Fleet.TryGet(driverId, out var asset) || asset.Kind != MapFleetKind.Driver)
                return false;
            return item.EligiblePresent
                ? item.IsEligible(MapFleetKind.Driver, driverId)
                : MapFleetDuties.Of(MapDispatch.Fleet, asset, MapDispatch.Road) == MapFleetDuty.Idle;
        }

        // ---------------------------------------------------------------- Drawing

        static string Line(string key)
        {
            return MapDispatchCard.Resolve(key) ?? "";
        }

        /// <summary>Everything in points from the screen's top left; <paramref name="unit"/> is canvas units in one.</summary>
        internal void Place(float unit, float width, float height, float band, float titleRight, float bandRight)
        {
            unit = Mathf.Max(0.0001f, unit);
            if (_listBox != null && !Mathf.Approximately(unit, _unit))
                Forget();
            _unit = unit;
            _w = width;
            _h = height;
            _band = band;
            _titleRight = titleRight;
            _bandRight = bandRight;
            _left = LeftPoints(width);
            Build();
            var frame = MapHudPalette.LineQuiet.GetHashCode() ^ (Mathf.RoundToInt(_unit * 1000f) * 397) ^ Mathf.RoundToInt(_w * 10f) * 31 ^ Mathf.RoundToInt(_h * 10f);
            DrawHistory();
            DrawTrucks(frame);
            var desk = !_detail;
            Turn(_desk, desk);
            if (desk)
            {
                Put(_desk, _left + DeskGap, 0f, DeskWidth, _h);
                TryRow(_truckId, out var truck);
                var has = TryJob(out var item);
                Turn(_deskHead, has);
                Turn(_road, has);
                Turn(_cardsBox, has);
                Turn(_cardPointer, has);
                Turn(_rest, !has);
                if (has)
                {
                    DrawHead(item, frame);
                    DrawRoad(item, truck, frame);
                    DrawCards(frame);
                    ChooseCard(item.ContractId);
                    FaceDepart(truck);
                }
                else
                {
                    DrawRest(truck, frame);
                }

                DrawDrivers(has ? item : default, has);
                DrawToast(has ? item.ContractId : "");
            }

            ChooseTruck();
            Tick(true);
        }

        /// <summary>A truck card's picture is a little wider than high.</summary>
        float TruckScene => Mathf.Min(Mathf.Round((_truckH - Inset * 2f) * 1.32f), Mathf.Round(_left * 0.32f));

        float DeskWidth => _w - _left - DeskGap;
        float Inner => DeskWidth - Pad * 2f;

        void Build()
        {
            if (_listBox != null)
                return;
            _truckPointer = OverlayWidgets.Node(transform, "TruckPointer");
            _truckPointer.gameObject.AddComponent<RectMask2D>();
            Centre(Diamond(_truckPointer, "Tip"), 0f, Pointer);
            _listBox = Viewport(transform, "Trucks", out _listContent, out _listScroll, true);
            _desk = UiGlass.Card(transform, "Desk", _unit, out _);
            _deskHead = OverlayWidgets.Node(_desk, "Head");
            _rest = OverlayWidgets.Node(_desk, "Rest");
            _road = OverlayWidgets.Node(_desk, "Road");
            _cardsBox = Viewport(_desk, "Postcards", out _cardsContent, out _cardsScroll, false);
            _cardPointer = Diamond(_cardsContent, "Pointer");
            _toast = OverlayWidgets.Node(_desk, "Toast");
            _drivers = OverlayWidgets.Node(_desk, "Drivers");
            _toast.gameObject.SetActive(false);
            _drivers.gameObject.SetActive(false);
        }

        /// <summary>The glass and every drawn part start again, for a screen of another size.</summary>
        internal void Forget()
        {
            for (var i = transform.childCount - 1; i >= 0; i--)
                Discard(transform.GetChild(i).gameObject);
            _listBox = null;
            _history = null;
            _depart = null;
            _driver = null;
            _origin = null;
            _destination = null;
            _buy = null;
            _demo = null;
            _fly = null;
            _headName = null;
            _toastText = null;
            _truckCards.Clear();
            _jobCards.Clear();
            _routeButtons.Clear();
            _driverButtons.Clear();
            _trucksKey = _cardsKey = _roadKey = _headKey = _restKey = _listChosen = _cardShown = "";
            EndFlight();
        }

        void DrawHistory()
        {
            if (_history == null)
            {
                _history = UiButtons.Secondary(transform, "JobsHistory", _unit);
                _history.onClick.AddListener(() => _view.OpenHistory());
            }

            var face = _history.GetComponent<UiButtonFace>();
            face.Label.text = Line(OpsContent.JobsHistory);
            face.Label.fontSize = UiType.Secondary.FontSize(_unit);
            var w = Mathf.Min(_left - _titleRight - Gap, MapTextFit.Width(face.Label, face.Label.text) / _unit + 22f);
            const float h = 32f;
            Put((RectTransform)_history.transform, _left - w, (_band - h) * 0.5f, w, h);
            face.Label.rectTransform.offsetMin = new Vector2(4f * _unit, 0f);
            face.Label.rectTransform.offsetMax = new Vector2(-4f * _unit, 0f);
            MapPackWidgets.FitLine(face.Label, UiType.MinPoints, _unit);
            face.FitTouch();
        }

        // ---------------------------------------------------------------- Left: the trucks

        void DrawTrucks(int frame)
        {
            var top = _band + 4f;
            Turn(_listBox, !_coming);
            Put(_listBox, 0f, top, _left, _h - top);
            var offered = _view.DemoToggleOffered;
            _key.Clear();
            _key.Append(frame).Append('|').Append(LocaleService.CurrentCode).Append('|').Append(offered).Append(MapDispatchDemo.Active);
            for (var i = 0; i < _trucks.Count; i++)
            {
                var row = _trucks[i];
                _key.Append('|').Append(row.Asset.AssetId).Append(row.Asset.Plate).Append((int)row.Duty).Append(row.Arrived).Append(row.Leaving)
                    .Append(row.Jobs).Append(row.Waiting).Append(row.Delivery.DestinationCityId).Append(row.Delivery.ExpectedArrivalAt)
                    .Append(Asks(row)).Append(row.Arrived ? MapDeliveryClaim.ButtonKey(row.Delivery.DeliveryId) : "").Append(row.Arrived && MapDeliveryClaim.Busy);
            }

            var key = _key.ToString();
            if (key == _trucksKey)
                return;
            _trucksKey = key;
            var keep = _listContent.anchoredPosition.y;
            Clear(_listContent);
            _truckCards.Clear();
            // A few trucks fill their column; many keep the low card and scroll.
            _asking.Clear();
            for (var i = 0; i < _trucks.Count; i++)
            {
                if (Asks(_trucks[i]))
                    _asking.Add(i);
            }

            var free = _h - top - (offered ? 2f : 1f) * (QuietRow + Gap) - _asking.Count * ClaimRow - Gap * (_trucks.Count - 1);
            _truckH = CardHeight(free / Mathf.Max(1, _trucks.Count), _h - top, _asking);
            var y = 0f;
            for (var i = 0; i < _trucks.Count; i++)
                y += TruckCardAt(_trucks[i], y) + Gap;
            _buy = Quiet(_listContent, "BuyTruck", UiIcons.Add, Line(OpsContent.JobsBoardBuy), y, QuietRow, OpenShop);
            y += QuietRow + Gap;
            _demo = null;
            if (offered)
            {
                _demo = Quiet(_listContent, "Demo", UiIcons.Restore, Line(MapDispatchDemo.Active ? OpsContent.RouteDemoClose : OpsContent.RouteDemoOpen), y, QuietRow, () => _view.ToggleDemo());
                y += QuietRow + Gap;
            }

            var height = y - Gap;
            _listContent.sizeDelta = new Vector2(0f, height * _unit);
            var room = _h - top;
            _listScroll.vertical = height > room + 0.5f;
            _listContent.anchoredPosition = new Vector2(0f, Mathf.Clamp(keep, 0f, Mathf.Max(0f, (height - room) * _unit)));
            _listChosen = "";
        }

        /// <summary>
        /// A card's height: what each can have when all fit. Else the list goes on under the bottom edge, and the edge
        /// falls in the middle of a card, so that is seen; never on a reward button (<paramref name="asking"/>: the
        /// cards that have one). Pure.
        /// </summary>
        internal static float CardHeight(float each, float room, List<int> asking)
        {
            if (each >= TruckLow)
                return Mathf.Min(Mathf.Floor(each), TruckHigh);
            var best = TruckLow;
            var least = float.MaxValue;
            for (var h = TruckHigh; h >= (asking.Count > 0 ? TruckLeast : TruckLow); h--)
            {
                var y = 0f;
                for (var i = 0; ; i++)
                {
                    var next = y + h + Gap + (asking.Contains(i) ? ClaimRow : 0f);
                    if (next > room)
                        break;
                    y = next;
                }

                var shown = (room - y) / h;
                var miss = shown > 0.85f ? 1f + shown : Mathf.Abs(shown - 0.5f);
                if (miss >= least)
                    continue;
                least = miss;
                best = h;
            }

            return best;
        }

        /// <summary>The reward button stands on the truck's own card; for the truck on the desk it is the desk's.</summary>
        bool Asks(TruckRow row)
        {
            return row.Arrived && !(_detail && row.Asset.AssetId == _truckId);
        }

        float TruckCardAt(TruckRow row, float y)
        {
            var arrived = row.Arrived;
            var asks = Asks(row);
            var h = _truckH + (asks ? ClaimRow : 0f);
            var root = UiGlass.Card(_listContent, "Truck", _unit, out var fill);
            Put(root, 0f, y, _left, h);
            var id = row.Asset.AssetId;
            MapPackWidgets.Tappable(root, fill, () => PickTruck(id));
            var card = new TruckCard { Id = id, Root = root, Fill = fill, Line = LineOf(root), Top = y, Height = h };

            // Home, the truck itself; away, the postcard of the city it drives to.
            var pictureH = _truckH - Inset * 2f;
            var window = MapPackWidgets.Window(root, "Scene", Inset, Inset, TruckScene, pictureH, UiMetrics.RadiusCard - Inset * 0.5f, MapPackWidgets.Base, _unit);
            window.SetSiblingIndex(card.Line.transform.GetSiblingIndex());
            var away = row.Duty == MapFleetDuty.OnDelivery && MapCityBanners.Get(row.Delivery.DestinationCityId) != null;
            if (away)
            {
                MapPackWidgets.City(window, "City", row.Delivery.DestinationCityId, 0f, 0f, TruckScene, pictureH, _unit);
            }
            else
            {
                var picture = FleetPictures.Of(MapFleetKind.Truck, row.Leaving ? MapFleetDuty.OnDelivery : row.Duty);
                var image = MapPackWidgets.Picture(window, "Picture", FleetPictures.Get(picture), 0f, 0f, TruckScene, pictureH, 0.62f, 0.5f, _unit);
                image.uvRect = FleetPictures.Close(picture, TruckScene / pictureH);
            }

            var x = Inset + TruckScene + 8f;
            var room = _left - x - 8f;
            var hasPlate = !string.IsNullOrEmpty(row.Asset.Plate);
            var name = MapFleetView.Title(root, hasPlate, MapDispatchCard.AssetName(MapDispatch.Fleet, MapFleetKind.Truck, id, LocaleService.CurrentCulture), Plate, 18f, _unit, out var plate, out var nameW, row.Asset.PlateCountry);
            var above = (_truckH - 38f) * 0.5f;
            Put(plate != null ? plate : name.rectTransform, x, above, Mathf.Min(nameW, room), 18f);
            var dot = OverlayWidgets.Image(root, "Dot", arrived ? MapHudPalette.Amber : row.Idle || row.Duty == MapFleetDuty.OnDelivery || row.Leaving ? MapHudPalette.Cyan : MapHudPalette.InkMuted, false, false);
            UiShapes.Round(dot, UiShapes.Fill(), UiMetrics.StatusDot * 0.5f * _unit);
            Put(dot.rectTransform, x, above + 27f, UiMetrics.StatusDot, UiMetrics.StatusDot);
            card.State = UiGlass.Label(root, "State", Small, _unit);
            Put(card.State.rectTransform, x + 11f, above + 22f, room - 11f, 16f);
            if (row.Duty == MapFleetDuty.OnDelivery && !arrived)
            {
                var track = OverlayWidgets.Image(root, "Track", MapHudPalette.Well, false, false);
                UiShapes.Round(track, UiShapes.Fill(), 1.5f * _unit);
                Put(track.rectTransform, x, _truckH - 5f, room, 3f);
                var done = OverlayWidgets.Image(track.transform, "Done", MapHudPalette.Cyan, false, false);
                UiShapes.Round(done, UiShapes.Fill(), 1.5f * _unit);
                card.Done = done.rectTransform;
                card.Done.anchorMin = Vector2.zero;
                card.Done.anchorMax = Vector2.up;
                card.Done.offsetMin = card.Done.offsetMax = Vector2.zero;
            }

            if (asks)
            {
                var delivery = row.Delivery.DeliveryId;
                card.Claim = UiButtons.Primary(root, "Claim", _unit);
                Put((RectTransform)card.Claim.transform, Inset, _truckH - 1f, _left - Inset * 2f, UiMetrics.PrimaryHeight);
                MapArrivalCopy.Button(card.Claim.GetComponent<UiButtonFace>(), delivery, Line);
                card.Claim.onClick.AddListener(() => Claim(delivery));
                FitButton(card.Claim, 6f);
            }

            _truckCards.Add(card);
            return h;
        }

        /// <summary>What a truck is doing, in the few words its card has room for.</summary>
        internal static string StateLine(TruckRow row, bool withCity = true)
        {
            var culture = LocaleService.CurrentCulture;
            if (row.Leaving)
                return Line(OpsContent.RouteDeparted);
            if (row.Duty == MapFleetDuty.OnDelivery)
            {
                var city = withCity ? CityName(row.Delivery.DestinationCityId) : "";
                if (row.Arrived || row.Delivery.ArrivalReady)
                    return MapDispatchCopy.Join(city, Line(OpsContent.RouteArrivalReady));
                if (!MapCountdownCopy.TryUtc(row.Delivery.ExpectedArrivalAt, out var arrival))
                    return MapDispatchCopy.Join(city, Line(OpsContent.FleetDutyOnDelivery));
                var left = MapCountdownCopy.Short(ClientServerClock.Until(arrival), culture, Line);
                return MapDispatchCopy.Join(city, left.Length > 0 ? left : Line(OpsContent.CountdownArrivalDue));
            }

            if (row.Duty == MapFleetDuty.Idle)
            {
                if (row.Waiting.Length > 0 && MapDispatch.Jobs.TryGet(row.Waiting, out var item))
                    return MapDispatchCopy.Join(withCity ? CityName(item.DestinationCityId) : "", Line(OpsContent.JobsBoardWaiting));
                return MapDispatchCopy.Join(Line(OpsContent.FleetDutyIdle), MapDispatchCopy.Format(Line(OpsContent.JobsBoardCount), row.Jobs.ToString("N0", culture), culture));
            }

            return Line(row.Duty == MapFleetDuty.Maintenance ? OpsContent.FleetDutyMaintenance : row.Duty == MapFleetDuty.Active ? OpsContent.FleetDutyActive : OpsContent.JobsEquipmentUnavailable);
        }

        /// <summary>The chosen truck's card, its pointer to the desk, and that it is in view.</summary>
        void ChooseTruck()
        {
            TruckCard chosen = null;
            for (var i = 0; i < _truckCards.Count; i++)
            {
                var card = _truckCards[i];
                var on = card.Id == _truckId;
                card.Fill.color = on ? Chosen : MapHudPalette.CardGlass;
                card.Line.color = on ? MapHudPalette.Cyan : MapHudPalette.LineQuiet;
                if (on)
                    chosen = card;
            }

            if (chosen == null)
            {
                Turn(_truckPointer, false);
                return;
            }

            var room = _h - _band - 4f;
            if (_listChosen != _truckId)
            {
                _listChosen = _truckId;
                var at = _listContent.anchoredPosition.y / _unit;
                var max = Mathf.Max(0f, _listContent.sizeDelta.y / _unit - room);
                at = Mathf.Clamp(Mathf.Clamp(at, chosen.Top + chosen.Height - room, chosen.Top), 0f, max);
                _listContent.anchoredPosition = new Vector2(0f, at * _unit);
            }

            PointTruck(chosen, room);
        }

        void PointTruck(TruckCard card, float room)
        {
            var middle = card.Top + _truckH * 0.5f - _listContent.anchoredPosition.y / _unit;
            var seen = middle > 4f && middle < room - 4f;
            Turn(_truckPointer, seen);
            if (seen)
                Put(_truckPointer, _left - 0.5f, _band + 4f + middle - Pointer, DeskGap, Pointer * 2f);
        }

        // ---------------------------------------------------------------- Right: the chosen job's name

        void DrawHead(MapJobsItem item, int frame)
        {
            var key = frame + "|" + LocaleService.CurrentCode + "|" + item.ContractId + "|" + item.Reward + "|" + OfferLeft(item);
            if (key == _headKey && _headName != null)
                return;
            _headKey = key;
            Clear(_deskHead);
            var w = Mathf.Max(60f, DeskWidth - _bandRight - Pad);
            Put(_deskHead, Pad, 0f, w, _band);
            var pay = _view.RewardCopy(item);
            _headName = UiGlass.Label(_deskHead, "Route", Head, _unit);
            _headName.supportRichText = true;
            _headName.text = _view.RouteCopy(item);
            var reward = UiGlass.Label(_deskHead, "Reward", new UiTextStyle(Head.Size, Head.Line, true, MapHudPalette.Amber), _unit);
            reward.text = pay;
            const float gap = 8f;
            // The two step down together, so the line stays one line.
            for (var size = Head.Size; size >= UiType.MinPoints; size -= 0.5f)
            {
                _headName.fontSize = reward.fontSize = Mathf.RoundToInt(size * _unit);
                if (Wide(_headName) + gap + Wide(reward) <= w)
                    break;
            }

            var nameW = Mathf.Min(Wide(_headName), w);
            Put(_headName.rectTransform, 0f, 3f, nameW, 22f);
            Put(reward.rectTransform, nameW + gap, 3f, Mathf.Max(1f, w - nameW - gap), 22f);
            _headFacts = UiGlass.Label(_deskHead, "Facts", UiType.Secondary, _unit);
            Put(_headFacts.rectTransform, 0f, 25f, w, 17f);
            var facts = MapDispatchCopy.Join(item.ColdChain ? Line(OpsContent.ColdChain) : "", _view.CargoLine(item));
            _headFacts.text = MapDispatchCopy.Join(facts, OfferLeft(item));
            MapPackWidgets.FitLine(_headFacts, UiType.MinPoints, _unit);
        }

        static string OfferLeft(MapJobsItem item)
        {
            return item.HasOfferExpiry && MapCountdownCopy.TryUtc(item.ExpiresAt, out var ends)
                ? MapCountdownCopy.OfferShort(ClientServerClock.Until(ends), LocaleService.CurrentCulture, Line)
                : "";
        }

        // ---------------------------------------------------------------- Right: the postcards

        void DrawCards(int frame)
        {
            _key.Clear();
            _key.Append(frame).Append('|').Append(LocaleService.CurrentCode).Append('|').Append(Mathf.RoundToInt(_cardsHeight * 10f));
            for (var i = 0; i < _jobs.Count; i++)
            {
                var item = _jobs[i];
                _key.Append('|').Append(item.ContractId).Append((int)item.ContractStatus).Append(item.Reward).Append(item.ColdChain)
                    .Append(MapJobsView.BonusMoney(item)).Append(MapDispatch.ChosenRoute(item));
            }

            var top = _band + 4f;
            // The pointer under the chosen card belongs to the row, so the row's window reaches below the cards.
            Put(_cardsBox, Pad, top, Inner, _cardsHeight + Pointer * 0.5f + 2f);
            var key = _key.ToString();
            if (key == _cardsKey)
                return;
            _cardsKey = key;
            var keep = _cardsContent.anchoredPosition.x;
            for (var i = 0; i < _jobCards.Count; i++)
                Discard(_jobCards[i].Root.gameObject);
            _jobCards.Clear();
            var count = _jobs.Count;
            var fit = Mathf.Max(1, Mathf.FloorToInt((Inner + Gap) / (CardMin + Gap)));
            // All of them side by side; when there are more, the next one looks in from the edge.
            var w = count <= fit
                ? Mathf.Min(CardMax, (Inner - Gap * (count - 1)) / count)
                : (Inner - Gap * Mathf.Max(1, fit - 1)) / (Mathf.Max(1, fit - 1) + 0.6f);
            w = Mathf.Max(Mathf.Min(CardMin, Inner), w);
            var times = TimesFit(w);
            for (var i = 0; i < count; i++)
                JobCardAt(_jobs[i], i * (w + Gap), w, _cardsHeight, times);
            _picturesOpen = Application.isPlaying ? 1 : count;
            for (var i = 0; i < _jobCards.Count && i < _picturesOpen; i++)
                Fill(_jobCards[i]);
            var width = count * (w + Gap) - Gap;
            _cardsContent.sizeDelta = new Vector2(width * _unit, 0f);
            _cardsScroll.horizontal = width > Inner + 0.5f;
            _cardsContent.anchoredPosition = new Vector2(Mathf.Clamp(keep, Mathf.Min(0f, (Inner - width) * _unit), 0f), 0f);
            _cardShown = "";
        }

        /// <summary>The road's time beside the pay, on every postcard or on none.</summary>
        bool TimesFit(float w)
        {
            var probe = UiGlass.Label(_cardsContent, "Probe", Pay, _unit);
            var fits = true;
            for (var i = 0; i < _jobs.Count && fits; i++)
            {
                probe.font = UiFonts.For(true);
                probe.fontSize = Pay.FontSize(_unit);
                var pay = Wide(probe, _view.RewardCopy(_jobs[i]));
                probe.font = UiFonts.For(false);
                probe.fontSize = Small.FontSize(_unit);
                fits = pay + Wide(probe, TimeOf(_jobs[i])) + 20f <= w;
            }

            Discard(probe.gameObject);
            return fits;
        }

        static string TimeOf(MapJobsItem item)
        {
            return item.TryRouteOption(MapDispatch.ChosenRoute(item), out var option) ? MapDispatchCopy.Duration(option.DurationMs, LocaleService.CurrentCulture) : "";
        }

        void JobCardAt(MapJobsItem item, float x, float w, float h, bool times)
        {
            var root = OverlayWidgets.Node(_cardsContent, "Postcard");
            Put(root, x, 0f, w, h);
            var window = MapPackWidgets.Window(root, "Window", 0f, 0f, w, h, UiMetrics.RadiusCard, MapPackWidgets.Base, _unit);
            var face = window.GetComponent<Image>();
            face.raycastTarget = true;
            var card = new JobCard { Id = item.ContractId, City = item.DestinationCityId, Root = root, Box = new Vector2(w, h) };
            card.Picture = MapPackWidgets.Picture(window, "City", null, 0f, 0f, w, h, 0.5f, 0.5f, _unit);
            var foot = Mathf.Min(h, 64f);
            MapPackWidgets.Fade(window, MapPackWidgets.Base, 0f, h - foot, w, foot, _unit);
            var id = item.ContractId;
            card.Button = MapPackWidgets.Tappable(root, face, () => PickJob(id));

            card.Name = UiGlass.Label(root, "Name", CityText, _unit);
            card.Name.text = CityName(item.DestinationCityId);
            Put(card.Name.rectTransform, 7f, h - 38f, w - 12f, 19f);
            MapPackWidgets.FitLine(card.Name, UiType.MinPoints, _unit);
            card.Pay = UiGlass.Label(root, "Pay", Pay, _unit);
            card.Pay.text = _view.RewardCopy(item);
            Put(card.Pay.rectTransform, 7f, h - 20f, w - 12f, 17f);
            MapPackWidgets.FitLine(card.Pay, UiType.MinPoints, _unit);
            if (times)
            {
                var time = UiGlass.Label(root, "Time", Small, _unit);
                time.alignment = TextAnchor.MiddleRight;
                time.text = TimeOf(item);
                var timeW = Wide(time);
                Put(time.rectTransform, w - 7f - timeW, h - 20f, timeW, 17f);
            }

            var right = 0f;
            if (item.ColdChain)
            {
                const float disc = 20f;
                var plate = OverlayWidgets.Image(root, "Cold", new Color(0.03f, 0.07f, 0.12f, 0.78f), false, false);
                UiShapes.Round(plate, UiShapes.Fill(), disc * 0.5f * _unit);
                Put(plate.rectTransform, w - disc - 5f, 5f, disc, disc);
                var flake = UiGlass.Icon(plate.transform, "Icon", UiIcons.ColdChain, 14f, MapHudPalette.Ice, _unit);
                Put(flake.rectTransform, 3f, 3f, 14f, 14f);
                right = disc + 4f;
            }

            var waits = item.ContractStatus == MapJobContractStatus.Accepted;
            var from = waits ? Line(OpsContent.JobsBoardWaiting) : CityName(item.OriginCityId) + " →";
            Tag(root, "From", from, waits ? MapHudPalette.Cyan : MapHudPalette.Ink, 5f, 5f, w - 10f - right);
            var bonus = MapJobsView.BonusMoney(item);
            if (bonus.Length > 0)
                Tag(root, "Bonus", MapDispatchCopy.Format(Line(OpsContent.JobsCityBonusShort), bonus, LocaleService.CurrentCulture), MapHudPalette.Amber, 5f, 25f, w - 10f);
            card.Line = UiGlass.Outline(root, MapHudPalette.LineQuiet, UiMetrics.RadiusCard, UiMetrics.LineWidth, _unit);
            _jobCards.Add(card);
        }

        void Tag(RectTransform parent, string name, string text, Color ink, float x, float y, float room)
        {
            const float h = 18f;
            var plate = OverlayWidgets.Image(parent, name, new Color(0.03f, 0.07f, 0.12f, 0.78f), false, false);
            UiShapes.Round(plate, UiShapes.Fill(), UiMetrics.RadiusBadge * _unit);
            var label = UiGlass.Label(plate.transform, "Label", SmallStrong, _unit);
            label.color = ink;
            label.text = text;
            var w = Mathf.Min(room, Wide(label) + 11f);
            Put(plate.rectTransform, x, y, w, h);
            Put(label.rectTransform, 5f, 0f, w - 9f, h);
            MapPackWidgets.FitLine(label, UiType.MinPoints, _unit);
        }

        static void Fill(JobCard card)
        {
            var texture = MapCityBanners.Get(card.City);
            card.Picture.texture = texture;
            card.Picture.enabled = texture != null;
            if (texture != null)
                card.Picture.uvRect = MapPackWidgets.CityPart(card.City, texture, card.Box.y / Mathf.Max(1f, card.Box.x));
        }

        void ChooseCard(string contractId)
        {
            JobCard chosen = null;
            for (var i = 0; i < _jobCards.Count; i++)
            {
                var card = _jobCards[i];
                var on = card.Id == contractId;
                card.Picture.color = on ? Color.white : Unchosen;
                card.Line.color = on ? MapHudPalette.Cyan : MapHudPalette.LineQuiet;
                card.Line.sprite = UiShapes.Line(UiMetrics.RadiusCard, on ? 2f : UiMetrics.LineWidth);
                if (on)
                    chosen = card;
            }

            Turn(_cardPointer, chosen != null);
            if (chosen == null)
                return;
            var x = chosen.Root.anchoredPosition.x / _unit;
            _cardPointer.SetAsFirstSibling();
            Centre(_cardPointer, x + chosen.Box.x * 0.5f, _cardsHeight);
            if (_cardShown == contractId)
                return;
            _cardShown = contractId;
            var width = _cardsContent.sizeDelta.x / _unit;
            var at = -_cardsContent.anchoredPosition.x / _unit;
            at = Mathf.Clamp(Mathf.Clamp(at, x + chosen.Box.x - Inner, x), 0f, Mathf.Max(0f, width - Inner));
            _cardsContent.anchoredPosition = new Vector2(-at * _unit, 0f);
        }

        // ---------------------------------------------------------------- Right: the road, the driver, the button

        /// <summary>The road under the postcards, from the bottom up: it says how high the postcards can be.</summary>
        void DrawRoad(MapJobsItem item, TruckRow truck, int frame)
        {
            var driver = DriverNow();
            var picked = MapDispatch.ChosenIndex(item);
            var events = MapRoadEventsStore.Current;
            _key.Clear();
            _key.Append(frame).Append('|').Append(LocaleService.CurrentCode).Append('|').Append(item.ContractId).Append((int)item.ContractStatus)
                .Append(picked).Append('|').Append(truck.Asset.AssetId).Append(truck.Asset.Plate).Append('|').Append(driver).Append(_driversOpen)
                .Append(MapJobsView.BonusMoney(item));
            for (var i = 0; i < item.RouteOptions.Length; i++)
            {
                var option = item.RouteOptions[i];
                _key.Append('|').Append(option.RouteId).Append(option.Settlement.NetReward).Append(option.DurationMs);
                for (var j = 0; j < option.ActiveEventIds.Length; j++)
                    _key.Append(option.ActiveEventIds[j]).Append(events.TryGet(option.ActiveEventIds[j], out var roadEvent) ? (int)roadEvent.Type : -1);
            }

            var key = _key.ToString();
            if (key == _roadKey)
                return;
            _roadKey = key;
            Clear(_road);
            _routeButtons.Clear();
            _facts.Clear();
            Put(_road, Pad, 0f, Inner, _h);
            var bottom = _h - Pad;
            _actionTop = bottom - UiMetrics.PrimaryHeight;
            var options = item.RouteOptions;
            var shown = Mathf.Min(options.Length, MapDispatchCard.MaxOptions);
            var chipW = shown > 0 ? (Inner - Gap * (shown - 1)) / shown : Inner;
            var tall = shown > 0 && !InTwoLines(options, shown, chipW, events);
            var facts = OverlayWidgets.Node(_road, "Facts");
            var factsH = DrawFacts(facts, item, picked, events);
            var chipH = shown == 0 ? 0f : tall ? 56f : 40f;
            var room = _actionTop - 5f - factsH - 5f - chipH - Pointer * 0.5f - 3f - (_band + 4f);
            if (!tall && room > 120f)
            {
                chipH = Mathf.Min(48f, chipH + (room - 120f) * 0.5f);
                room -= chipH - 40f;
            }

            _cardsHeight = Mathf.Clamp(room, CardsMinHeight, CardsMaxHeight);
            _roadTop = _band + 4f + _cardsHeight + Pointer * 0.5f + 3f;
            for (var i = 0; i < shown; i++)
                RouteChip(options[i], i, i == picked, i * (chipW + Gap), _roadTop, chipW, chipH, tall, events, options.Length == 1);
            Put(facts, 0f, _roadTop + chipH + 5f, Inner, factsH);
            // More screen than the cards can fill: the button stays under the road, not at the far end.
            _actionTop = Mathf.Min(_actionTop, _roadTop + chipH + factsH + 10f + 24f);
            DrawActions(item, truck, driver);
        }

        bool InTwoLines(MapRouteOption[] options, int count, float chipW, MapRoadEventsSnapshot events)
        {
            var probe = UiGlass.Label(_road, "Probe", Kind, _unit);
            var fits = true;
            for (var i = 0; i < count && fits; i++)
            {
                probe.fontSize = Kind.FontSize(_unit);
                probe.font = UiFonts.For(false);
                var first = 18f + Wide(probe, Line(MapDispatchCopy.KindKey(options[i].Kind)) + (count == 1 ? " · " + Line(OpsContent.RouteOnly) : "")) + 20f * Mathf.Min(2, options[i].ActiveEventIds.Length);
                probe.font = UiFonts.For(true);
                probe.fontSize = Mathf.RoundToInt(13f * _unit);
                var second = Wide(probe, MapDispatchCopy.Duration(options[i].DurationMs, LocaleService.CurrentCulture)) + 8f + Wide(probe, Net(options[i]));
                fits = Mathf.Max(first, second) + 14f <= chipW;
            }

            Discard(probe.gameObject);
            return fits;
        }

        static string Net(MapRouteOption option)
        {
            var culture = LocaleService.CurrentCulture;
            var settlement = option.Settlement;
            var money = settlement.Present ? MapDispatchCopy.Money(settlement.NetReward, settlement.Currency, settlement.Scale, culture) : "";
            return money.Length > 0 ? MapDispatchCopy.Format(Line(OpsContent.RouteNet), money, culture) : "";
        }

        void RouteChip(MapRouteOption option, int index, bool on, float x, float y, float w, float h, bool tall, MapRoadEventsSnapshot events, bool only)
        {
            var root = UiGlass.Card(_road, "Road" + index, _unit, out var fill);
            Put(root, x, y, w, h);
            fill.color = on ? Chosen : MapHudPalette.CardGlass;
            LineOf(root).color = on ? MapHudPalette.Cyan : MapHudPalette.LineQuiet;
            var grow = Mathf.Max(0f, (UiMetrics.MinTouch - h) * 0.5f) * _unit;
            fill.raycastPadding = new Vector4(0f, -grow, 0f, -grow);
            var button = MapPackWidgets.Tappable(root, fill, () => PickRoute(index));
            _routeButtons.Add(button);
            const float side = 7f;
            var step = tall ? (h - 6f) / 3f : (h - 4f) * 0.5f;
            var y0 = tall ? 3f : 2f;
            var icon = UiGlass.Icon(root, "Kind", on ? UiIcons.Picked : MapDispatchCopy.KindIcon(option.Kind), 14f, MapDispatchCopy.OptionColor(on), _unit);
            Put(icon.rectTransform, side, y0 + (step - 14f) * 0.5f, 14f, 14f);

            var end = w - side;
            var ids = option.ActiveEventIds;
            for (var i = 0; i < ids.Length && i < 2; i++)
            {
                var type = events.TryGet(ids[i], out var roadEvent) ? roadEvent.Type : MapRoadEventType.Unknown;
                var picture = OverlayWidgets.Image(root, "Event" + i, MapDispatchCopy.EventPictureTint(type), false, false);
                picture.sprite = MapDispatchCopy.EventPicture(type);
                picture.preserveAspect = true;
                Put(picture.rectTransform, end - 18f, y0 + (step - 18f) * 0.5f, 18f, 18f);
                end -= 20f;
            }

            var kind = UiGlass.Label(root, "Name", Kind, _unit);
            kind.color = on ? MapHudPalette.Cyan : MapHudPalette.InkSecondary;
            kind.text = Line(MapDispatchCopy.KindKey(option.Kind)) + (only ? " · " + Line(OpsContent.RouteOnly) : "");
            Put(kind.rectTransform, side + 18f, y0, end - side - 18f, step);
            MapPackWidgets.FitLine(kind, UiType.MinPoints, _unit);

            var time = UiGlass.Label(root, "Time", Value, _unit);
            time.text = MapDispatchCopy.Duration(option.DurationMs, LocaleService.CurrentCulture);
            var net = UiGlass.Label(root, "Net", Value, _unit);
            net.text = Net(option);
            if (tall)
            {
                Put(time.rectTransform, side, y0 + step, w - side * 2f, step);
                Put(net.rectTransform, side, y0 + step * 2f, w - side * 2f, step);
                MapPackWidgets.FitLine(net, UiType.MinPoints, _unit);
                return;
            }

            for (var size = Value.Size; size >= UiType.MinPoints; size -= 0.5f)
            {
                time.fontSize = net.fontSize = Mathf.RoundToInt(size * _unit);
                if (Wide(time) + 8f + Wide(net) <= w - side * 2f)
                    break;
            }

            net.alignment = TextAnchor.MiddleRight;
            Put(time.rectTransform, side, y0 + step - 1f, w - side * 2f, step);
            Put(net.rectTransform, side, y0 + step - 1f, w - side * 2f, step);
        }

        /// <summary>
        /// Everything else the chosen road and the job have to say, icon by icon: the distance, the pass, the toll, the
        /// events with their place and time, the speed premium, the new city's bonus. It takes the lines it needs.
        /// </summary>
        float DrawFacts(RectTransform parent, MapJobsItem item, int picked, MapRoadEventsSnapshot events)
        {
            var culture = LocaleService.CurrentCulture;
            var x = 0f;
            var y = 0f;
            var km = MapJobsView.TitleDistanceKm(item);
            if (km >= 0)
                Fact(parent, UiIcons.Get(UiIcons.Distance), MapHudPalette.InkMuted, MapDispatchCopy.Km(km, culture), MapHudPalette.InkSecondary, ref x, ref y);
            if (picked >= 0)
            {
                var option = item.RouteOptions[picked];
                var settlement = option.Settlement;
                if (option.MountainPass)
                    Fact(parent, UiIcons.Get(UiIcons.MountainPass), MapHudPalette.InkMuted, Line(OpsContent.RouteMountain), MapHudPalette.InkSecondary, ref x, ref y);
                var toll = settlement.Present ? MapDispatchCopy.Money(settlement.TollCost, settlement.Currency, settlement.Scale, culture) : "";
                if (toll.Length > 0)
                    Fact(parent, UiIcons.Get(UiIcons.Toll), MapHudPalette.InkMuted, MapDispatchCopy.Format(Line(OpsContent.RouteTollShort), toll, culture), MapHudPalette.InkSecondary, ref x, ref y);
                if (settlement.Present && settlement.HasSpeedPremium)
                    Fact(parent, UiIcons.Get(UiIcons.SpeedPremium), MapHudPalette.InkMuted, MapDispatchCopy.Format(Line(OpsContent.RouteSpeedPremium), settlement.SpeedPremiumText(culture), culture), MapHudPalette.InkSecondary, ref x, ref y);
                var unknown = false;
                for (var i = 0; i < option.ActiveEventIds.Length; i++)
                {
                    var id = option.ActiveEventIds[i];
                    var known = events.TryGet(id, out var roadEvent);
                    if (!known && unknown)
                        continue;
                    unknown |= !known;
                    var type = known ? roadEvent.Type : MapRoadEventType.Unknown;
                    option.TryExtraMs(id, out var extra);
                    var copy = known ? MapRoadEventChip.PlaceCopy(roadEvent.Type, extra, roadEvent.PlaceKey, roadEvent.EdgeId) : Line(OpsContent.RouteEventUnknown);
                    Fact(parent, MapDispatchCopy.EventPicture(type), MapDispatchCopy.EventPictureTint(type), copy, type == MapRoadEventType.ClearRoad ? MapHudPalette.Cyan : MapDispatchCopy.EventColor, ref x, ref y);
                }
            }

            var bonus = MapJobsView.BonusMoney(item);
            if (bonus.Length > 0)
                Fact(parent, UiIcons.Get(UiIcons.City), MapHudPalette.Amber, MapDispatchCopy.Format(Line(OpsContent.JobsCityBonus), bonus, culture), MapHudPalette.Amber, ref x, ref y);
            if (item.HasRequirements)
            {
                var needs = Line(OpsContent.JobsRequirements) + " " + (item.RequirementTruck + " " + item.RequirementDriver + " " + item.RequirementTrailer).Trim();
                Fact(parent, UiIcons.Get(UiIcons.Contracts), MapHudPalette.InkMuted, needs, MapHudPalette.InkSecondary, ref x, ref y);
            }

            return _facts.Count == 0 ? 0f : y + FactRow;
        }

        void Fact(RectTransform parent, Sprite sprite, Color tint, string text, Color ink, ref float x, ref float y)
        {
            if (string.IsNullOrEmpty(text))
                return;
            const float icon = 15f;
            const float apart = 12f;
            var label = UiGlass.Label(parent, "Fact", Small, _unit);
            label.color = ink;
            label.text = text;
            var w = Wide(label);
            if (x > 0f && x + icon + 4f + w > Inner)
            {
                x = 0f;
                y += FactRow;
            }

            var mark = OverlayWidgets.Image(parent, "Icon", tint, false, false);
            mark.sprite = sprite;
            mark.preserveAspect = true;
            Put(mark.rectTransform, x, y + (FactRow - icon) * 0.5f, icon, icon);
            Put(label.rectTransform, x + icon + 4f, y, Mathf.Min(w, Inner - x - icon - 4f), FactRow);
            if (w > Inner - icon - 4f)
                MapPackWidgets.FitLine(label, UiType.MinPoints, _unit);
            _facts.Add(label.text);
            x += icon + 4f + w + apart;
        }

        void DrawActions(MapJobsItem item, TruckRow truck, string driver)
        {
            const float h = UiMetrics.SecondaryHeight;
            var y = _actionTop + (UiMetrics.PrimaryFace - h) * 0.5f;
            var plate = MapDispatchCard.AssetName(MapDispatch.Fleet, MapFleetKind.Truck, truck.Asset.AssetId, LocaleService.CurrentCulture);
            _depart = UiButtons.Primary(_road, "Depart", _unit);
            var face = _depart.GetComponent<UiButtonFace>();
            face.Label.text = MapDispatchCopy.Format(Line(OpsContent.JobsBoardSend), plate, LocaleService.CurrentCulture);
            var most = Inner * 0.46f;
            var departW = Mathf.Clamp(Wide(face.Label) + 28f, 150f, most);
            _depart.onClick.AddListener(() => Depart());

            var driverText = driver.Length > 0
                ? MapDispatchCard.AssetName(MapDispatch.Fleet, MapFleetKind.Driver, driver, LocaleService.CurrentCulture)
                : Line(OpsContent.JobsNoFreeDriver);
            _driver = Labelled("Driver", UiIcons.Driver, driverText, UiIcons.ChevronUp, out var driverW);
            _driver.onClick.AddListener(ToggleDrivers);
            if (driver.Length == 0)
            {
                var label = _driver.GetComponent<UiButtonFace>().Label;
                label.color = MapHudPalette.Warn;
            }

            var wide = true;
            _origin = Labelled("ShowOrigin", UiIcons.Origin, Line(OpsContent.JobsShowOrigin), "", out var originW);
            _destination = Labelled("ShowDestination", UiIcons.Destination, Line(OpsContent.JobsShowDestination), "", out var destinationW);
            if (originW + destinationW + driverW + departW + Gap * 3f > Inner)
            {
                wide = false;
                Relabel(_origin, Line(OpsContent.JobsBoardFrom), out originW);
                Relabel(_destination, Line(OpsContent.JobsBoardTo), out destinationW);
            }

            _origin.onClick.AddListener(() => _view.TryFocusOrigin());
            _destination.onClick.AddListener(() => _view.TryFocusDestination());
            var over = originW + destinationW + driverW + departW + Gap * 3f - Inner;
            if (over > 0f)
            {
                // The names hold; the big button's own words step down a little.
                var give = Mathf.Min(over, departW - 130f);
                departW -= give;
                over -= give;
                driverW -= Mathf.Max(0f, over);
            }

            var spare = Inner - (originW + destinationW + driverW + departW + Gap * 3f);
            if (spare > 0f && wide)
                departW += Mathf.Min(spare, 60f);
            Put((RectTransform)_origin.transform, 0f, y, originW, h);
            Put((RectTransform)_destination.transform, originW + Gap, y, destinationW, h);
            Put((RectTransform)_depart.transform, Inner - departW, _actionTop, departW, UiMetrics.PrimaryHeight);
            Put((RectTransform)_driver.transform, Inner - departW - Gap - driverW, y, driverW, h);
            Finish(_origin, false);
            Finish(_destination, false);
            Finish(_driver, true);
            FitButton(_depart, 6f);
        }

        const float LabelLeft = 30f;

        /// <summary>A glass button with an icon before its words (and a mark after them): as wide as they need.</summary>
        Button Labelled(string name, string icon, string text, string after, out float width)
        {
            var button = UiButtons.Secondary(_road, name, _unit);
            var face = button.GetComponent<UiButtonFace>();
            face.Label.fontSize = Mathf.RoundToInt(13f * _unit);
            var mark = UiGlass.Icon(face.Face, "Mark", icon, 16f, MapHudPalette.Cyan, _unit);
            Put(mark.rectTransform, 9f, 10f, 16f, 16f);
            if (after.Length > 0)
            {
                var tail = UiGlass.Icon(face.Face, "After", after, 16f, MapHudPalette.InkMuted, _unit);
                var rect = tail.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0.5f);
                rect.anchoredPosition = new Vector2(-6f * _unit, 0f);
            }

            face.Label.text = text;
            width = LabelLeft + Wide(face.Label) + (after.Length > 0 ? 26f : 10f);
            return button;
        }

        void Relabel(Button button, string text, out float width)
        {
            var label = button.GetComponent<UiButtonFace>().Label;
            label.text = text;
            width = LabelLeft + Wide(label) + 10f;
        }

        void Finish(Button button, bool after)
        {
            var face = button.GetComponent<UiButtonFace>();
            face.Label.alignment = TextAnchor.MiddleLeft;
            face.Label.rectTransform.offsetMin = new Vector2(LabelLeft * _unit, 0f);
            face.Label.rectTransform.offsetMax = new Vector2(-(after ? 24f : 6f) * _unit, 0f);
            MapPackWidgets.FitLine(face.Label, UiType.MinPoints, _unit);
            face.FitTouch();
        }

        void FitButton(Button button, float side)
        {
            var face = button.GetComponent<UiButtonFace>();
            face.Label.rectTransform.offsetMin = new Vector2(side * _unit, 0f);
            face.Label.rectTransform.offsetMax = new Vector2(-side * _unit, 0f);
            MapPackWidgets.FitLine(face.Label, UiType.MinPoints, _unit);
            face.FitTouch();
        }

        void FaceDepart(TruckRow truck)
        {
            if (_depart == null)
                return;
            var face = _depart.GetComponent<UiButtonFace>();
            if (MapJobsDeparture.Busy || MapDispatch.Busy)
                face.Load(Line(OpsContent.RouteSending));
            else
                face.Enable();
        }

        // ---------------------------------------------------------------- Right: nothing to send

        /// <summary>A free truck without a job, a truck in the workshop: its picture, what is so, and until when.</summary>
        void DrawRest(TruckRow truck, int frame)
        {
            var next = MapJobsContractsRead.NextOffersUtc;
            var body = _coming ? "" : truck.Leaving ? ""
                : !truck.Idle ? Line(OpsContent.JobsBoardRest)
                : next.HasValue ? MapCountdownCopy.NextJobs(ClientServerClock.Until(next.Value), LocaleService.CurrentCulture, Line) : "";
            var title = _coming ? Line(OpsContent.JobsLoading) : truck.Idle ? Line(OpsContent.JobsBoardNone) : StateLine(truck);
            var key = frame + "|" + (_coming ? "" : truck.Asset.AssetId) + "|" + (int)truck.Duty + "|" + title + "|" + body;
            if (key == _restKey && _restTitle != null)
                return;
            _restKey = key;
            Clear(_rest);
            Put(_rest, 0f, 0f, DeskWidth, _h);
            var picture = FleetPictures.Of(MapFleetKind.Truck, truck.Leaving ? MapFleetDuty.OnDelivery : truck.Duty);
            var window = MapPackWidgets.Window(_rest, "Scene", 0f, 0f, DeskWidth, _h, UiMetrics.RadiusCard, MapPackWidgets.Base, _unit);
            var image = MapPackWidgets.Picture(window, "Picture", FleetPictures.Get(picture), 0f, 0f, DeskWidth, _h, 0.55f, 0.5f, _unit);
            image.color = new Color(0.86f, 0.88f, 0.92f, 1f);
            var foot = Mathf.Min(_h, 128f);
            MapPackWidgets.Fade(window, MapPackWidgets.Base, 0f, _h - foot, DeskWidth, foot, _unit);
            if (!_coming)
            {
                var plateText = MapDispatchCard.AssetName(MapDispatch.Fleet, MapFleetKind.Truck, truck.Asset.AssetId, LocaleService.CurrentCulture);
                var name = MapFleetView.Title(_rest, !string.IsNullOrEmpty(truck.Asset.Plate), plateText, UiType.CardTitleStrong, 24f, _unit, out var plate, out var plateW, truck.Asset.PlateCountry);
                Put(plate != null ? plate : name.rectTransform, 14f, _h - 88f, plateW, 24f);
            }

            _restTitle = UiGlass.Label(_rest, "Title", UiType.PanelTitle, _unit);
            _restTitle.text = title;
            Put(_restTitle.rectTransform, 14f, _h - 60f, DeskWidth - 28f, 24f);
            MapPackWidgets.FitLine(_restTitle, UiType.MinPoints, _unit);
            _restBody = UiGlass.Label(_rest, "Body", UiType.Body, _unit);
            _restBody.color = MapHudPalette.InkSecondary;
            _restBody.text = body;
            Put(_restBody.rectTransform, 14f, _h - 35f, DeskWidth - 28f, 20f);
            MapPackWidgets.FitLine(_restBody, UiType.MinPoints, _unit);
        }

        // ---------------------------------------------------------------- Over the desk: the drivers, a word

        void DrawDrivers(MapJobsItem item, bool has)
        {
            Turn(_drivers, has && _driversOpen);
            if (!has || !_driversOpen)
                return;
            Clear(_drivers);
            _driverButtons.Clear();
            _driverIds.Clear();
            Put(_drivers, 0f, 0f, DeskWidth, _h);
            // A tap beside the sheet closes it.
            var veil = OverlayWidgets.Image(_drivers, "Veil", new Color(0.02f, 0.05f, 0.08f, 0.45f), false, true);
            UiShapes.Round(veil, UiShapes.Fill(), UiMetrics.RadiusCard * _unit);
            OverlayWidgets.Stretch(veil.rectTransform);
            var outside = veil.gameObject.AddComponent<Button>();
            outside.transition = Selectable.Transition.None;
            outside.onClick.AddListener(ToggleDrivers);
            var fleet = MapDispatch.Fleet;
            for (var i = 0; fleet.Assets != null && i < fleet.Assets.Length; i++)
            {
                if (CanDrive(item, fleet.Assets[i].AssetId))
                    _driverIds.Add(fleet.Assets[i].AssetId);
            }

            const float row = UiMetrics.MinTouch;
            var chip = (RectTransform)_driver.transform;
            var w = Mathf.Max(190f, chip.sizeDelta.x / _unit);
            var x = Mathf.Clamp(Pad + (chip.anchoredPosition.x + chip.sizeDelta.x) / _unit - w, Pad, DeskWidth - Pad - w);
            var most = _actionTop - Gap - Pad;
            var count = Mathf.Max(1, _driverIds.Count);
            var h = Mathf.Min(most, count * row + 8f);
            var sheet = UiGlass.Panel(_drivers, "Sheet", _unit, UiMetrics.RadiusCard, out var fill);
            fill.color = OverlayWidgets.OpaqueCard;
            fill.raycastTarget = true;
            Put(sheet, x, _actionTop - Gap - h, w, h);
            var box = Viewport(sheet, "Rows", out var content, out var scroll, true);
            Put(box, 4f, 4f, w - 8f, h - 8f);
            content.sizeDelta = new Vector2(0f, count * row * _unit);
            scroll.vertical = count * row > h - 8f + 0.5f;
            var now = DriverNow();
            if (_driverIds.Count == 0)
            {
                var none = UiGlass.Label(content, "None", UiType.Secondary, _unit);
                none.text = Line(OpsContent.JobsNoFreeDriver);
                Put(none.rectTransform, 8f, 0f, w - 24f, row);
                return;
            }

            for (var i = 0; i < _driverIds.Count; i++)
            {
                var id = _driverIds[i];
                var on = id == now;
                var face = OverlayWidgets.Image(content, "Driver" + i, on ? Chosen : OverlayWidgets.Clear, false, true);
                UiShapes.Round(face, UiShapes.Fill(), (UiMetrics.RadiusCard - 3f) * _unit);
                Put(face.rectTransform, 0f, i * row, w - 8f, row);
                _driverButtons.Add(MapPackWidgets.Tappable(face.rectTransform, face, () => PickDriver(id)));
                var window = MapPackWidgets.Window(face.transform, "Seat", 5f, 5f, 46f, row - 10f, 7f, MapPackWidgets.Base, _unit);
                var seat = MapPackWidgets.Picture(window, "Picture", FleetPictures.Get(FleetPictures.SeatYard), 0f, 0f, 46f, row - 10f, 0.62f, 0.5f, _unit);
                seat.uvRect = FleetPictures.Close(FleetPictures.SeatYard, 46f / (row - 10f));
                var label = UiGlass.Label(face.transform, "Name", UiType.Body, _unit);
                label.color = on ? MapHudPalette.Cyan : MapHudPalette.Ink;
                label.text = MapDispatchCard.AssetName(fleet, MapFleetKind.Driver, id, LocaleService.CurrentCulture);
                Put(label.rectTransform, 59f, 0f, w - 8f - 59f - (on ? 26f : 6f), row);
                MapPackWidgets.FitLine(label, UiType.MinPoints, _unit);
                if (!on)
                    continue;
                var check = UiGlass.Icon(face.transform, "Check", UiIcons.Picked, 16f, MapHudPalette.Cyan, _unit);
                Put(check.rectTransform, w - 8f - 24f, (row - 16f) * 0.5f, 16f, 16f);
            }
        }

        /// <summary>Why the truck did not leave, over the postcards' feet; a tap puts it away.</summary>
        void DrawToast(string contractId)
        {
            var key = contractId.Length == 0 || MapJobsDeparture.Busy ? "" : MapJobsDeparture.MessageFor(contractId);
            Turn(_toast, key.Length > 0);
            if (key.Length == 0)
                return;
            if (_toastText == null)
            {
                var face = OverlayWidgets.Image(_toast, "Face", OverlayWidgets.OpaqueCard, false, true);
                UiShapes.Round(face, UiShapes.Fill(), UiMetrics.RadiusCard * _unit);
                OverlayWidgets.Stretch(face.rectTransform);
                UiGlass.Outline(_toast, MapHudPalette.WarnLine, UiMetrics.RadiusCard, UiMetrics.LineWidth, _unit);
                var icon = UiGlass.Icon(_toast, "Icon", UiIcons.RoadEvent, UiMetrics.IconRow, MapHudPalette.Warn, _unit);
                Put(icon.rectTransform, 10f, 14f, UiMetrics.IconRow, UiMetrics.IconRow);
                _toastText = UiGlass.Label(_toast, "Text", UiType.Secondary, _unit);
                _toastText.color = MapHudPalette.Ink;
                _toastText.horizontalOverflow = HorizontalWrapMode.Wrap;
                MapPackWidgets.Tappable(_toast, face, () =>
                {
                    MapJobsDeparture.Dismiss();
                    _view.Refresh();
                });
            }

            _toastText.text = Line(key);
            var h = UiMetrics.MinTouch;
            Put(_toast, Pad, _roadTop - h - 2f, Inner, h);
            Put(_toastText.rectTransform, 34f, 2f, Inner - 44f, h - 4f);
        }

        // ---------------------------------------------------------------- Time

        void Update()
        {
            if (!Application.isPlaying || !_shown)
                return;
            if (_picturesOpen < _jobCards.Count)
                Fill(_jobCards[_picturesOpen++]);
            MoveFlight();
            Glow();
            FollowPointer();
            _poll += Time.unscaledDeltaTime;
            if (_poll >= 0.25f)
            {
                _poll = 0f;
                Tick(false);
            }

            if (!MapDispatchDemo.Active)
                return;
            _demoPoll += Time.unscaledDeltaTime;
            if (_demoPoll < 1f)
                return;
            _demoPoll = 0f;
            // The demo plays the server: a delay lands or a truck arrives, whichever truck the desk is on.
            MapDispatchDemo.Advance();
        }

        void FollowPointer()
        {
            for (var i = 0; i < _truckCards.Count; i++)
            {
                if (_truckCards[i].Id != _truckId)
                    continue;
                PointTruck(_truckCards[i], _h - _band - 4f);
                return;
            }
        }

        /// <summary>The countdowns and the roads driven; a minute that changes on the desk draws it again.</summary>
        internal void Tick(bool all)
        {
            for (var i = 0; i < _truckCards.Count && i < _trucks.Count; i++)
            {
                var row = _trucks[i];
                var card = _truckCards[i];
                if (card.Done != null && MapCountdownCopy.TryUtc(row.Delivery.ExpectedArrivalAt, out var arrival)
                    && MapCountdownCopy.TryUtc(row.Delivery.StartedAt, out var start) && start < arrival)
                    card.Done.anchorMax = new Vector2(MapRouteLayer.ScheduleShare(ClientServerClock.UtcNow.Ticks, start.Ticks, arrival.Ticks, null, null, 0), 1f);
                if (!all && card.Done == null)
                    continue;
                var line = StateLine(row);
                if (card.Said == line)
                    continue;
                card.Said = line;
                card.State.text = line;
                MapPackWidgets.FitLine(card.State, Small.FontSize(_unit), UiType.MinPoints, _unit);
                if (card.State.text == line)
                    continue;
                // A long city name: the state alone. The card's picture and the desk have the city.
                card.State.text = StateLine(row, false);
                MapPackWidgets.FitLine(card.State, Small.FontSize(_unit), UiType.MinPoints, _unit);
            }

            var bucket = DeskClock();
            if (all)
            {
                _clockBucket = bucket;
                return;
            }

            if (bucket == _clockBucket)
                return;
            _clockBucket = bucket;
            _view.Refresh();
        }

        /// <summary>Changes when a time on the desk reads differently or an offer ends.</summary>
        long DeskClock()
        {
            var sum = 0L;
            for (var i = 0; i < _jobs.Count; i++)
            {
                if (_jobs[i].HasOfferExpiry && MapCountdownCopy.TryUtc(_jobs[i].ExpiresAt, out var ends))
                    sum = sum * 31L + MapCountdownCopy.Bucket(ClientServerClock.Until(ends));
            }

            if (_jobs.Count == 0 && MapJobsContractsRead.NextOffersUtc.HasValue)
                sum = MapCountdownCopy.Bucket(ClientServerClock.Until(MapJobsContractsRead.NextOffersUtc.Value));
            return sum;
        }

        // ---------------------------------------------------------------- The postcard flies to its truck

        Texture _heldPicture;
        Rect _heldPart;
        Rect _heldFrom;

        /// <summary>Where the chosen postcard is, before the desk moves on.</summary>
        void Remember(MapJobsItem item)
        {
            _heldPicture = null;
            for (var i = 0; i < _jobCards.Count; i++)
            {
                if (_jobCards[i].Id != item.ContractId)
                    continue;
                _heldPicture = _jobCards[i].Picture.texture;
                _heldPart = _jobCards[i].Picture.uvRect;
                _heldFrom = BoxOf(_jobCards[i].Root);
                return;
            }
        }

        /// <summary>A node's rect in this board's space, in points from its top left.</summary>
        Rect BoxOf(RectTransform rect)
        {
            var mine = (RectTransform)transform;
            var a = mine.InverseTransformPoint(rect.TransformPoint(rect.rect.min));
            var b = mine.InverseTransformPoint(rect.TransformPoint(rect.rect.max));
            var frame = mine.rect;
            return Rect.MinMaxRect((a.x - frame.xMin) / _unit, (frame.yMax - b.y) / _unit, (b.x - frame.xMin) / _unit, (frame.yMax - a.y) / _unit);
        }

        void Fly(string truckId)
        {
            EndFlight();
            _glowOn = truckId;
            if (!Application.isPlaying || _heldPicture == null || (EffectsForTests ?? (_effects ??= new FacilityEffectsSettings()).Current) == FacilityEffectsQuality.Low)
                return;
            _fly = MapPackWidgets.Window(transform, "Flight", _heldFrom.x, _heldFrom.y, _heldFrom.width, _heldFrom.height, UiMetrics.RadiusCard, MapPackWidgets.Base, _unit);
            _flyPicture = MapPackWidgets.Picture(_fly, "City", null, 0f, 0f, _heldFrom.width, _heldFrom.height, 0.5f, 0.5f, _unit);
            _flyPicture.texture = _heldPicture;
            _flyPicture.uvRect = _heldPart;
            _flyPicture.enabled = true;
            OverlayWidgets.Stretch(_flyPicture.rectTransform);
            _flyFrom = _heldFrom;
            _flyTo = truckId;
            _flyAt = 0f;
        }

        void MoveFlight()
        {
            if (_flyAt < 0f || _fly == null)
                return;
            _flyAt += Mathf.Min(Time.unscaledDeltaTime, FlyStep);
            var t = Mathf.Clamp01(_flyAt / FlySeconds);
            TruckCard target = null;
            for (var i = 0; i < _truckCards.Count; i++)
            {
                if (_truckCards[i].Id == _flyTo)
                    target = _truckCards[i];
            }

            if (target == null || t >= 1f)
            {
                EndFlight();
                _glowAt = Time.unscaledTime;
                return;
            }

            _fly.SetAsLastSibling();
            var ease = t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
            var to = BoxOf(target.Root);
            to = new Rect(to.x + Inset, to.y + Inset, TruckScene, _truckH - Inset * 2f);
            var lift = Mathf.Sin(ease * Mathf.PI) * 26f;
            Put(_fly, Mathf.Lerp(_flyFrom.x, to.x, ease), Mathf.Lerp(_flyFrom.y, to.y, ease) - lift, Mathf.Lerp(_flyFrom.width, to.width, ease), Mathf.Lerp(_flyFrom.height, to.height, ease));
        }

        void EndFlight()
        {
            _flyAt = -1f;
            _flyTo = "";
            if (_fly != null)
                Discard(_fly.gameObject);
            _fly = null;
            _flyPicture = null;
        }

        /// <summary>The truck that just took its postcard lights up once.</summary>
        void Glow()
        {
            if (_glowAt < 0f)
                return;
            var t = Mathf.Clamp01((Time.unscaledTime - _glowAt) / GlowSeconds);
            for (var i = 0; i < _truckCards.Count; i++)
            {
                if (_truckCards[i].Id == _glowOn)
                    _truckCards[i].Fill.color = Color.Lerp(MapHudPalette.CyanFill, _glowOn == _truckId ? Chosen : MapHudPalette.CardGlass, t);
            }

            if (t >= 1f)
                _glowAt = -1f;
        }

        // ---------------------------------------------------------------- Small parts

        static string CityName(string cityId)
        {
            return MapCities.TryGet(cityId, out var city) ? MapCities.Name(city, LocaleService.CurrentCode) : Line(OpsContent.JobsDestinationUnknown);
        }

        void Put(RectTransform rect, float x, float y, float w, float h)
        {
            MapPackWidgets.Put(rect, x, y, w, h, _unit);
        }

        float Wide(Text label)
        {
            return MapTextFit.Width(label, label.text) / _unit + 1f;
        }

        float Wide(Text label, string text)
        {
            return MapTextFit.Width(label, text) / _unit + 1f;
        }

        static void Turn(Component item, bool on)
        {
            if (item != null && item.gameObject.activeSelf != on)
                item.gameObject.SetActive(on);
        }

        static Image LineOf(RectTransform card)
        {
            return card.Find("Line").GetComponent<Image>();
        }

        RectTransform Diamond(Transform parent, string name)
        {
            var image = OverlayWidgets.Image(parent, name, MapHudPalette.Cyan, false, false);
            UiShapes.Round(image, UiShapes.Fill(), 2f * _unit);
            var rect = image.rectTransform;
            rect.localRotation = Quaternion.Euler(0f, 0f, 45f);
            return rect;
        }

        void Centre(RectTransform rect, float x, float y)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(Pointer * _unit, Pointer * _unit);
            rect.anchoredPosition = new Vector2(x * _unit, -y * _unit);
        }

        /// <summary>A quiet row at the list's end: an icon and a word.</summary>
        Button Quiet(RectTransform parent, string name, string icon, string text, float y, float h, Action onTap)
        {
            var root = OverlayWidgets.Node(parent, name);
            Put(root, 0f, y, _left, h);
            var face = OverlayWidgets.Image(root, "Face", OverlayWidgets.Clear, false, true);
            UiShapes.Round(face, UiShapes.Fill(), UiMetrics.RadiusCard * _unit);
            OverlayWidgets.Stretch(face.rectTransform);
            face.raycastPadding = new Vector4(0f, -2f * _unit, 0f, -2f * _unit);
            UiGlass.Outline(root, MapHudPalette.LineQuiet, UiMetrics.RadiusCard, UiMetrics.LineWidth, _unit);
            var label = UiGlass.Label(root, "Label", UiType.Secondary, _unit);
            label.text = text;
            var w = Mathf.Min(Wide(label), _left - 44f);
            var x = (_left - w - 22f) * 0.5f;
            var mark = UiGlass.Icon(root, "Icon", icon, 16f, MapHudPalette.Cyan, _unit);
            Put(mark.rectTransform, x, (h - 16f) * 0.5f, 16f, 16f);
            Put(label.rectTransform, x + 22f, 0f, w, h);
            MapPackWidgets.FitLine(label, UiType.MinPoints, _unit);
            return MapPackWidgets.Tappable(root, face, onTap);
        }

        static RectTransform Viewport(Transform parent, string name, out RectTransform content, out ScrollRect scroll, bool down)
        {
            var box = OverlayWidgets.Node(parent, name);
            var catcher = box.gameObject.AddComponent<Image>();
            catcher.color = OverlayWidgets.Clear;
            box.gameObject.AddComponent<RectMask2D>();
            content = OverlayWidgets.Node(box, "Content");
            content.anchorMin = down ? new Vector2(0f, 1f) : Vector2.zero;
            content.anchorMax = down ? Vector2.one : Vector2.up;
            content.pivot = new Vector2(0f, 1f);
            content.sizeDelta = Vector2.zero;
            content.anchoredPosition = Vector2.zero;
            scroll = box.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = box;
            scroll.content = content;
            scroll.horizontal = !down;
            scroll.vertical = down;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 24f;
            return box;
        }

        static void Clear(RectTransform parent)
        {
            for (var i = parent.childCount - 1; i >= 0; i--)
                Discard(parent.GetChild(i).gameObject);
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
    }
}
