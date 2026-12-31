using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// Ş9 headquarters screen (owner, 21 Dec: first run, after sign-in and before the guide; once for players from
    /// before v2.0 too). Fleet's glass side panel over the map's right side (<see cref="MapHeadquartersLayout"/>), so
    /// the map stays in view: the title, one line on what the choice does, a search field and the 81 province centres
    /// in alphabetical order, each as its painted picture (first minutes, 31 Dec, owner: the plain list looked like a
    /// form). A tap on a picture, or on a city on the map, opens that city: its large picture, the cargo it is known
    /// for and the two neighbours that open with it; "Another city" goes back to the list. The one
    /// primary button ("Make Nevşehir my HQ") opens an irreversible confirmation; its Confirm sends
    /// <c>selectHeadquarters</c> once (<see cref="MapCityCommands"/>: one intent per tap, never retried, behind
    /// LIVE_HOLD). On success the card celebrates the headquarters with the two free neighbours from the backend's
    /// result and "Continue" closes it. The client neither computes the free neighbours nor opens a city: the city state is
    /// read again. There is no close button: the screen opens again on the map until the backend has a headquarters.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapHeadquartersPanel : MonoBehaviour
    {
        public const string ObjectName = "HeadquartersPanel";
        public const string CardName = "HeadquartersCard";
        public const string SearchName = "HeadquartersSearch";
        public const string ListName = "HeadquartersList";
        public const string ChooseName = "HeadquartersChoose";
        public const string ConfirmName = "HeadquartersConfirm";
        public const string ConfirmYesName = "HeadquartersConfirmYes";
        public const string ConfirmNoName = "HeadquartersConfirmNo";
        public const string RowPrefix = "City_";
        public const string NeighbourPrefix = "HeadquartersNeighbour_";
        public const string OtherName = "HeadquartersOther";

        /// <summary>The round badge on the done card's picture, in points, and how far it hangs below it.</summary>
        const float BadgeSize = 44f;
        const float BadgeHang = 7f;

        /// <summary>The dark plate a name stands on over a picture: the job cards' one.</summary>
        static readonly Color TagPlate = new Color(0.03f, 0.07f, 0.12f, 0.78f);

        /// <summary>A neighbour that is not open yet: the job cards' dimming of an unchosen picture.</summary>
        static readonly Color NotYet = new Color(0.74f, 0.77f, 0.82f, 1f);

        /// <summary>
        /// Barlow's line (ascent 1000 + descent 200 per 1000 units): a line box shorter than 1.2 em with vertical
        /// truncation draws nothing (akış-3: "+1.550 LGC ilk sevkiyat bonusu" in a 14 pt box at 12 pt).
        /// </summary>
        public const float FontLine = 1.2f;

        public enum Phase
        {
            Choosing = 0,
            Confirming = 1,
            Sending = 2,
            Done = 3
        }

        static MapHeadquartersPanel _open;

        /// <summary>True while a headquarters screen is open and not yet done: map city taps select a city here.</summary>
        public static bool Choosing => _open != null && _open.isActiveAndEnabled && _open._phase != Phase.Done;

        /// <summary>True while a headquarters screen is open in any phase.</summary>
        public static bool AnyOpen => _open != null && _open.isActiveAndEnabled;

        /// <summary>Raised when the player closes the done card (the first run moves on to the guide).</summary>
        public static event Action Finished;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _open = null;
            Finished = null;
        }

        /// <summary>Test seam: the command path (MapCityCommands.SelectHeadquarters in the game).</summary>
        internal Action<string, Action<MapCityCommandOutcome>> Send = MapCityCommands.SelectHeadquarters;

        readonly List<int> _shown = new List<int>(81);
        RectTransform[] _rows;
        Image[] _rowWindows;
        RawImage[] _rowPictures;
        bool[] _rowLoaded;
        Image[] _rowFills;
        Image[] _rowTags;
        Text[] _rowNames;
        Text[] _rowPlates;
        int[] _order;
        int _selected = -1;
        /// <summary>The chosen city's face shows; false is the list (nothing chosen, or "Another city").</summary>
        bool _opened;
        /// <summary>This screen itself is moving the map's selection: its echo is not a tap.</summary>
        bool _marking;
        Phase _phase;
        bool _built;
        string _painted;
        string _statusKey = string.Empty;
        string[] _freeNeighbours = new string[0];
        // Akış 7: the selected city's two free neighbours from the backend's preview ("" without one).
        string _previewFirst = "";
        string _previewSecond = "";
        int _cityVersion = -1;
        const float FreeHeight = 20f;
        readonly RectTransform[] _neighbourCards = new RectTransform[2];
        readonly Image[] _neighbourWindows = new Image[2];
        readonly RawImage[] _neighbourPictures = new RawImage[2];
        readonly Image[] _neighbourTags = new Image[2];
        readonly Text[] _neighbourNames = new Text[2];
        readonly Image[] _neighbourBonusTags = new Image[2];
        readonly Text[] _neighbourBonus = new Text[2];
        string[] _framed = new string[0];
        Vector2Int _fittedScreen;
        Rect _fittedSafe;
        MapHeadquartersLayout _layout;
        float _unit = 1f;
        MapMarkerLayer _markers;

        RectTransform _card;
        Text _title;
        Text _body;
        InputField _search;
        Text _searchText;
        Text _searchHint;
        ScrollRect _scroll;
        ListDrag _listDrag;
        CanvasGroup[] _rowGroups;
        RectTransform _content;
        Text _empty;
        Text _status;
        Button _choose;
        Text _chooseLabel;
        RectTransform _confirm;
        RectTransform _confirmCard;
        Text _confirmTitle;
        Text _confirmBody;
        Text _confirmFree;
        Button _confirmYes;
        Button _confirmNo;
        Button _other;
        Image _hero;
        RawImage _heroPicture;
        Image _heroFade;
        Image _heroPlate;
        Text _heroPlateText;
        Text _heroName;
        RectTransform _facts;
        Text _factsTitle;
        Image _dryIcon;
        Text _dry;
        Image _coldIcon;
        Text _cold;
        RectTransform _badge;
        UiCelebration _celebration;
        FacilityEffectsSettings _effects;
        Image _confirmWindow;
        RawImage _confirmPicture;
        Image _cardFill;
        Image _confirmFill;
        Image[] _rowLines;

        public bool IsOpen => gameObject.activeSelf;
        public Phase Current => _phase;
        public string SelectedCityId => _selected >= 0 ? MapCities.All[_selected].Id : string.Empty;
        public int ShownCount => _shown.Count;
        public Button ChooseButton => _choose;
        public Button ConfirmYes => _confirmYes;
        public Button ConfirmNo => _confirmNo;
        public InputField Search => _search;
        public string TitleText => _title != null ? _title.text : string.Empty;
        public string BodyText => _body != null && _body.gameObject.activeSelf ? _body.text : string.Empty;
        public string ChooseText => _chooseLabel != null ? _chooseLabel.text : string.Empty;
        public string StatusText => _status != null ? _status.text : string.Empty;
        public string ConfirmTitleText => _confirmTitle != null ? _confirmTitle.text : string.Empty;

        /// <summary>True while the chosen city's face shows in the list's place.</summary>
        public bool CityOpen => _phase != Phase.Done && _opened && _selected >= 0;

        /// <summary>Akış 7: the same line in the confirmation ("" without one).</summary>
        public string ConfirmFreeText => _confirmFree != null && _confirmFree.gameObject.activeSelf ? _confirmFree.text : string.Empty;

        internal Text StatusLabel => _status;
        internal RectTransform NeighbourCard(int index) => index >= 0 && index < 2 ? _neighbourCards[index] : null;
        internal RawImage NeighbourPicture(int index) => index >= 0 && index < 2 ? _neighbourPictures[index] : null;
        internal Text NeighbourName(int index) => index >= 0 && index < 2 ? _neighbourNames[index] : null;
        internal Text NeighbourBonus(int index) => index >= 0 && index < 2 ? _neighbourBonus[index] : null;
        internal Text BodyLabel => _body;
        internal Text TitleLabel => _title;
        internal Button OtherButton => _other;
        internal RawImage CityPicture => _heroPicture;
        internal Text CityNameLabel => _heroName;
        internal RectTransform Badge => _badge;
        internal UiCelebration Celebration => _celebration;

        /// <summary>The chosen city's dry and cold cargo ("" without them); tests read them.</summary>
        internal Text DryCargo => _dry;
        internal Text ColdCargo => _cold;
        internal RectTransform Facts => _facts;

        /// <summary>The cities the map was last asked to frame (the selected city first); tests read it.</summary>
        internal string[] FramedCityIds => _framed;

        /// <summary>What LateUpdate does when the city read changes; edit mode tests call it.</summary>
        internal void PaintForTests() => Paint();
        internal Text ConfirmFreeLabel => _confirmFree;
        internal RectTransform ConfirmCardRect => _confirmCard;

        /// <summary>Akış 7: the city ids the map is asked to light ("" for none).</summary>
        internal string PreviewFirst => _previewFirst;
        internal string PreviewSecond => _previewSecond;
        internal Image CardFill => _cardFill;
        internal ScrollRect List => _scroll;

        /// <summary>The row of <paramref name="cityId"/> and its outline (tests check the selection mark).</summary>
        internal RectTransform Row(string cityId)
        {
            var i = MapCities.IndexOf(cityId);
            return i >= 0 && _rows != null ? _rows[i] : null;
        }

        /// <summary>The city picture in the row, or null (tests check it is there once the row shows).</summary>
        internal RawImage RowPicture(string cityId)
        {
            var i = MapCities.IndexOf(cityId);
            return i >= 0 && _rowPictures != null ? _rowPictures[i] : null;
        }

        internal Text RowName(string cityId)
        {
            var i = MapCities.IndexOf(cityId);
            return i >= 0 && _rowNames != null ? _rowNames[i] : null;
        }

        internal Image RowLine(string cityId)
        {
            var i = MapCities.IndexOf(cityId);
            return i >= 0 && _rowLines != null ? _rowLines[i] : null;
        }

        internal Image RowFill(string cityId)
        {
            var i = MapCities.IndexOf(cityId);
            return i >= 0 && _rowFills != null ? _rowFills[i] : null;
        }

        internal Image ConfirmFill => _confirmFill;
        public bool ConfirmOpen => _confirm != null && _confirm.gameObject.activeSelf;
        internal RectTransform CardRect => _card;
        internal MapHeadquartersLayout Layout => _layout;

        /// <summary>The city id shown at list position <paramref name="index"/> (after the search), or "".</summary>
        public string ShownCityId(int index) => index >= 0 && index < _shown.Count ? MapCities.All[_shown[index]].Id : string.Empty;

        /// <summary>The row button for <paramref name="cityId"/> (tests tap it), or null.</summary>
        public Button RowButton(string cityId)
        {
            var i = MapCities.IndexOf(cityId);
            return i >= 0 && _rows != null && _rows[i] != null ? _rows[i].GetComponent<Button>() : null;
        }

        /// <summary>Opens the screen on the root canvas above <paramref name="anchor"/>.</summary>
        public static MapHeadquartersPanel Open(Transform anchor)
        {
            var panel = AccountOverlay.FindOrCreate<MapHeadquartersPanel>(anchor, ObjectName);
            if (panel != null)
                panel.SetOpen(true);
            return panel;
        }

        public void SetOpen(bool open)
        {
            BuildIfNeeded();
            if (open)
            {
                transform.SetAsLastSibling();
                _phase = Phase.Choosing;
                _statusKey = string.Empty;
                // A fresh choice: neither the last player's search nor their city stays.
                _selected = -1;
                _opened = false;
                _search.SetTextWithoutNotify(string.Empty);
                ApplyFilter();
                _content.anchoredPosition = Vector2.zero;
                _open = this;
                HookMarkers();
                Fit(Screen.width, Screen.height, Screen.safeArea);
                Paint();
                ShowCountry();
            }
            else if (_open == this)
            {
                _celebration.Stop();
                ClearMapPreview();
                UnhookMarkers();
                // The ring of the chosen city goes with the screen; the headquarters keeps its own mark.
                if (_markers != null)
                    _markers.ClearSelection();
                _open = null;
            }

            if (gameObject.activeSelf != open)
                gameObject.SetActive(open);
        }

        void OnDestroy()
        {
            if (_open == this)
                _open = null;
            ClearMapPreview();
            UnhookMarkers();
        }

        void ClearMapPreview()
        {
            _previewFirst = "";
            _previewSecond = "";
            if (_markers != null)
                _markers.ClearPreview();
        }

        void HookMarkers()
        {
            if (_markers == null)
                _markers = FindAnyObjectByType<MapMarkerLayer>();
            if (_markers != null)
            {
                _markers.SelectionChanged -= OnMapSelection;
                _markers.SelectionChanged += OnMapSelection;
                _markers.HidesLocks = true;
            }
        }

        void UnhookMarkers()
        {
            if (_markers == null)
                return;
            _markers.SelectionChanged -= OnMapSelection;
            _markers.HidesLocks = false;
        }

        void OnMapSelection()
        {
            if (_marking || _phase != Phase.Choosing || _markers == null)
                return;
            var id = _markers.SelectedId;
            if (!string.IsNullOrEmpty(id))
                Select(id, false);
            // Akış-2 (2): a tap on the map frames the city and its neighbours too (the city itself is already in view).
            if (!string.IsNullOrEmpty(id) && _selected >= 0 && MapCities.All[_selected].Id == id)
                FocusMap(_selected);
        }

        /// <summary>
        /// Selects <paramref name="cityId"/> (a row's or the map's tap): its face opens, the ring on the map goes to it and
        /// its picture in the list is marked and in view for the way back.
        /// </summary>
        public void Select(string cityId, bool focusMap = true)
        {
            if (_phase != Phase.Choosing)
                return;
            var index = MapCities.IndexOf(cityId);
            if (index < 0)
                return;
            _selected = index;
            _opened = true;
            _statusKey = string.Empty;
            if (!_shown.Contains(index) && _search != null && _search.text.Length > 0)
            {
                _search.SetTextWithoutNotify(string.Empty);
                ApplyFilter();
            }

            PaintSelection();
            ScrollIntoView(index);
            Paint();
            MarkOnMap();
            if (focusMap)
                FocusMap(index);
        }

        /// <summary>"Another city": back to the list, where the last one is marked; the map's ring and lights go.</summary>
        public void ShowList()
        {
            if (_phase != Phase.Choosing || !_opened)
                return;
            _opened = false;
            _statusKey = string.Empty;
            Paint();
            MarkOnMap();
            LoadPictures(Application.isPlaying ? 1 : int.MaxValue);
            ShowCountry();
        }

        /// <summary>
        /// The map's ring is on the city this screen shows (31 Dec: a city chosen in the list left the ring on the one
        /// tapped before), also after a tap on the empty map; the list has none.
        /// </summary>
        void MarkOnMap()
        {
            if (_markers == null || _phase == Phase.Done)
                return;
            var id = CityOpen ? MapCities.All[_selected].Id : null;
            if (_markers.SelectedId == id)
                return;
            _marking = true;
            if (id == null)
                _markers.ClearSelection();
            else
                _markers.Select(id);
            _marking = false;
        }

        /// <summary>
        /// Akış-2 (2), owner's Play at dac6e41 (2a): the two lit free neighbours sat under this panel at 844x390.
        /// The map now pans and zooms so the city and both neighbours (the backend's preview, when it has come) show
        /// in the map left of the panel (<see cref="MapHeadquartersLayout.MapWindow"/>).
        /// </summary>
        void FocusMap(int index) => FocusMap(index, _previewFirst, _previewSecond);

        /// <summary>Frames the city at <paramref name="index"/> and the given neighbours (Akış-2 (2) and (c)).</summary>
        void FocusMap(int index, string first, string second)
        {
            if (index < 0 || index >= MapCities.All.Length)
                return;
            _framed = new[] { MapCities.All[index].Id, first ?? "", second ?? "" };
            if (!Application.isPlaying)
                return;
            var rig = FindAnyObjectByType<MapCameraRig>();
            if (rig == null)
                return;
            var count = FramePoints(index, first, second, _framePoints);
            // By the eastern border the map cannot slide far enough for the whole region to leave the panel: then the
            // three cities alone, as close as the map goes.
            if (!rig.FramePoints(_framePoints, AddRegion(_framePoints, count), MapSide(), true))
                rig.FramePoints(_framePoints, count, MapSide(), true);
        }

        /// <summary>Close enough to see the region (31 Dec), with the country round the first point as far as the border.</summary>
        internal static int AddRegion(Vector2[] points, int count)
        {
            MapFrames.Turkey(out var min, out var max);
            var around = Vector2.one * ((max.x - min.x) * RegionShare);
            points[count] = Vector2.Max(points[0] - around, min);
            points[count + 1] = Vector2.Min(points[0] + around, max);
            return count + 2;
        }

        /// <summary>The list has every city to choose from: so has the map, all of it left of the panel (31 Dec: the east lay under it).</summary>
        void ShowCountry()
        {
            if (!Application.isPlaying)
                return;
            var rig = FindAnyObjectByType<MapCameraRig>();
            if (rig == null)
                return;
            MapFrames.Turkey(out _framePoints[0], out _framePoints[1]);
            rig.FramePoints(_framePoints, 2, MapSide(), true);
        }

        static Rect MapSide()
        {
            return MapHeadquartersLayout.MapWindow(Screen.width, Screen.height, Screen.safeArea, UiScale.Screen(Screen.height));
        }

        /// <summary>How much of the country shows on each side of the chosen city, as a share of its width.</summary>
        const float RegionShare = 0.15f;

        readonly Vector2[] _framePoints = new Vector2[5];

        /// <summary>The projected city at <paramref name="index"/> and the neighbours that are known cities; returns how many.</summary>
        internal static int FramePoints(int index, string first, string second, Vector2[] points)
        {
            var count = 0;
            if (index < 0 || index >= MapCities.All.Length || points == null || points.Length < 3)
                return 0;
            var city = MapCities.All[index];
            points[count++] = MapProjection.Project(city.Latitude, city.Longitude);
            if (!string.IsNullOrEmpty(first) && MapCities.TryGet(first, out var a))
                points[count++] = MapProjection.Project(a.Latitude, a.Longitude);
            if (!string.IsNullOrEmpty(second) && MapCities.TryGet(second, out var b))
                points[count++] = MapProjection.Project(b.Latitude, b.Longitude);
            return count;
        }

        /// <summary>The primary button: opens the irreversible confirmation for the selected city.</summary>
        public void Choose()
        {
            if (_phase == Phase.Done)
            {
                Close();
                return;
            }

            if (_phase != Phase.Choosing || _selected < 0)
                return;
            _phase = Phase.Confirming;
            Paint();
        }

        /// <summary>The confirmation's Back: nothing was sent, the choice stays open.</summary>
        public void Back()
        {
            if (_phase != Phase.Confirming)
                return;
            _phase = Phase.Choosing;
            Paint();
        }

        /// <summary>The confirmation's Confirm: one selectHeadquarters for the selected city.</summary>
        public void Confirm()
        {
            if (_phase != Phase.Confirming || _selected < 0 || Send == null)
                return;
            _phase = Phase.Sending;
            _statusKey = OpsContent.HqBusy;
            Paint();
            var cityId = MapCities.All[_selected].Id;
            Send(cityId, outcome => OnSent(cityId, outcome));
        }

        void OnSent(string cityId, MapCityCommandOutcome outcome)
        {
            if (this == null)
                return;
            if (outcome.Ok)
            {
                _phase = Phase.Done;
                _statusKey = string.Empty;
                _freeNeighbours = outcome.Headquarters != null ? outcome.Headquarters.FreeNeighbourCityIds : new string[0];
                AppAnalytics.Events.HeadquartersSelected(cityId);
                Paint();
                Celebrate();
                // Akış-2 (c): the map shows the headquarters and both free neighbours left of the done card.
                var hasTwo = _freeNeighbours.Length >= 2;
                FocusMap(_selected, hasTwo ? _freeNeighbours[0] : "", hasTwo ? _freeNeighbours[1] : "");
                return;
            }

            if (outcome.DetailsCode == "HEADQUARTERS_ALREADY_SELECTED")
            {
                // Chosen already (another device, an earlier tap whose answer was lost): show what the backend has,
                // the facility's city (Merkez, the facility marker) and the offers included.
                MapCityStateRead.RequestTrustedRefresh();
                MapFacilityWarehouseRead.RequestTrustedRefresh();
                // The trucks' plates carry the headquarters' province code.
                MapFleetStateRead.RequestTrustedRefresh();
                MapJobsContractsRead.RequestTrustedRefresh();
                Close();
                return;
            }

            _phase = Phase.Choosing;
            _statusKey = outcome.LiveHold || outcome.Fault == ClientCallableFault.NetworkUnavailable
                || outcome.Fault == ClientCallableFault.Timeout || outcome.Fault == ClientCallableFault.ServerUnavailable
                ? OpsContent.HqOffline
                : OpsContent.HqFailed;
            Paint();
        }

        /// <summary>The company has its first home: a level-up's badge, confetti (by Effects quality), sound and short vibration.</summary>
        void Celebrate()
        {
            _celebration.Play(_card, _badge, UiFeel.Read(ref _effects));
            UiSoundPlayer.Play(this, UiSoundCue.LevelUp);
            UiSoundPlayer.Pulse(this, UiHapticMoment.LevelUp);
        }

        void Close()
        {
            SetOpen(false);
            Finished?.Invoke();
        }

        void LateUpdate()
        {
            if (!_built)
                return;
            if (_fittedScreen.x != Screen.width || _fittedScreen.y != Screen.height || _fittedSafe != Screen.safeArea)
                Fit(Screen.width, Screen.height, Screen.safeArea);
            if (_painted != LocaleService.CurrentCode)
            {
                _order = MapHeadquartersList.Order(LocaleService.CurrentCode);
                ApplyFilter();
                Paint();
            }

            SettleList(Time.unscaledDeltaTime);
            // One picture a frame: eighty-one at once would stop the first screen a new player touches.
            LoadPictures(1);
            MarkOnMap();

            // Akış 7: the city read (and its preview) arrived or changed while the screen is open.
            if (_cityVersion != MapCityStore.Version)
                Paint();

            // Chosen elsewhere while this was open: nothing to choose any more.
            if (_phase == Phase.Choosing && MapCityStore.Current.HasHeadquarters)
                Close();
        }

        static string Lookup(string key) => FacilityHud.Lookup(OpsContent.Table, key);

        string SelectedName => _selected >= 0 ? MapCities.Name(MapCities.All[_selected], LocaleService.CurrentCode) : string.Empty;

        static string CityName(string cityId)
        {
            return MapCities.TryGet(cityId, out var city) ? MapCities.Name(city, LocaleService.CurrentCode) : cityId;
        }

        void Paint()
        {
            if (!_built)
                return;
            _painted = LocaleService.LoadedCode(OpsContent.Table);
            _cityVersion = MapCityStore.Version;
            var done = _phase == Phase.Done;
            var city = CityOpen;
            ReadPreview(done);
            if (done)
            {
                _title.text = OverlayWidgets.Format(Lookup(OpsContent.HqDoneTitle), SelectedName);
                _body.text = _freeNeighbours.Length >= 2
                    ? OverlayWidgets.Format(Lookup(PaysBonus ? OpsContent.HqDoneBodyBonus : OpsContent.HqDoneBody), CityName(_freeNeighbours[0]), CityName(_freeNeighbours[1]))
                    : Lookup(OpsContent.HqDoneBodyNone);
            }
            else
            {
                _title.text = Lookup(OpsContent.HqTitle);
                _body.text = Lookup(OpsContent.HqBody);
            }

            _title.alignment = done ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            _body.alignment = done ? TextAnchor.MiddleCenter : TextAnchor.UpperLeft;
            SetActive(_body.gameObject, done || (!city && _layout.ShowsBody));
            SetActive(_search.gameObject, !done && !city);
            SetActive(_scroll.gameObject, !done && !city);
            _searchHint.text = Lookup(OpsContent.HqSearch);
            _empty.text = Lookup(OpsContent.HqNone);
            SetActive(_empty.gameObject, !done && !city && _shown.Count == 0);
            SetActive(_other.gameObject, city);
            _other.interactable = _phase == Phase.Choosing;
            SetLabel(_other, Lookup(OpsContent.HqOther));
            _chooseLabel.text = done
                ? Lookup(OpsContent.HqContinue)
                : city ? OverlayWidgets.Format(Lookup(OpsContent.HqChoose), SelectedName) : Lookup(OpsContent.HqPick);
            var ready = done || (_phase == Phase.Choosing && city);
            var face = _choose.GetComponent<UiButtonFace>();
            if (ready)
                face.Enable();
            else
                face.Disable(string.Empty);
            SetActive(_choose.gameObject, done || city);

            var refused = Refused;
            var free = _previewFirst.Length > 0
                ? OverlayWidgets.Format(Lookup(OpsContent.HqFreePreview), CityName(_previewFirst), CityName(_previewSecond))
                : string.Empty;
            // A refusal takes the neighbours' place; else the line says what the two pictures under it are (Akış 7).
            _status.text = _statusKey.Length > 0 ? Lookup(_statusKey) : city && _previewFirst.Length > 0 ? Lookup(OpsContent.HqFreeTitle) : string.Empty;
            _status.color = _statusKey.Length > 0 ? MapHudPalette.Warn : MapHudPalette.Cyan;
            SetActive(_status.gameObject, city && _status.text.Length > 0);
            PaintCity(city || done, done);
            PaintNeighbours(done, city && !refused);

            var confirming = _phase == Phase.Confirming || _phase == Phase.Sending;
            _confirmFree.text = free;
            SetActive(_confirmFree.gameObject, confirming && free.Length > 0);
            SetActive(_confirm.gameObject, confirming);
            if (confirming)
            {
                _confirm.SetAsLastSibling();
                _confirmTitle.text = OverlayWidgets.Format(Lookup(OpsContent.HqConfirmTitle), SelectedName);
                _confirmBody.text = OverlayWidgets.Format(Lookup(OpsContent.HqConfirmBody), SelectedName);
                var yes = _confirmYes.GetComponent<UiButtonFace>();
                var no = _confirmNo.GetComponent<UiButtonFace>();
                yes.Enable();
                no.Enable();
                SetLabel(_confirmYes, Lookup(OpsContent.HqConfirmYes));
                SetLabel(_confirmNo, Lookup(OpsContent.HqConfirmNo));
                if (_phase == Phase.Sending)
                {
                    yes.Load(Lookup(OpsContent.HqBusy));
                    no.Disable(string.Empty);
                }

                if (_fittedScreen.x > 0)
                    FitConfirm(_fittedScreen.x, _fittedScreen.y, CanvasScale(), _unit);
            }

            PaintRows();
            PlaceFace();
        }

        /// <summary>The read after the choice named both neighbours' first delivery bonus.</summary>
        bool PaysBonus => NeighbourBonusText(_freeNeighbours[0]).Length > 0 && NeighbourBonusText(_freeNeighbours[1]).Length > 0;

        /// <summary>The backend or the connection said no to the last try, and the choice is open again.</summary>
        bool Refused => _phase == Phase.Choosing && _statusKey.Length > 0;

        float CanvasScale()
        {
            var canvas = GetComponentInParent<Canvas>();
            return canvas != null && canvas.rootCanvas.scaleFactor > 0.0001f ? canvas.rootCanvas.scaleFactor : 1f;
        }

        /// <summary>The chosen city's large picture with its plate and name, and the cargo it is known for (the city read's, §7).</summary>
        void PaintCity(bool shows, bool done)
        {
            SetActive(_hero.gameObject, shows);
            SetActive(_badge.gameObject, done);
            if (!shows || _selected < 0)
            {
                SetActive(_facts.gameObject, false);
                return;
            }

            var id = MapCities.All[_selected].Id;
            var texture = MapCityBanners.Get(id);
            _heroPicture.texture = texture;
            _heroPicture.enabled = texture != null;
            _confirmPicture.texture = texture;
            _confirmPicture.enabled = texture != null;
            _heroPlateText.text = MapCities.All[_selected].Plate;
            _heroName.text = SelectedName;
            // The done card says the name in its title; the badge stands where it was.
            SetActive(_heroPlate.gameObject, !done);
            SetActive(_heroName.gameObject, !done);
            var dry = "";
            var cold = "";
            var known = !done && MapCargoCopy.TryTypical(MapCityStore.Current, id, Lookup, out dry, out cold);
            SetActive(_facts.gameObject, known);
            _factsTitle.text = Lookup(OpsContent.CityTypicalTitle);
            _dry.text = known ? dry : string.Empty;
            _cold.text = known ? cold : string.Empty;
        }

        /// <summary>
        /// Akış 7: the selected city's two free neighbours from the backend's read (§7 headquartersOptions), shown
        /// before Confirm and lit on the map. Without the preview there is no line and no highlight; never computed.
        /// </summary>
        void ReadPreview(bool done)
        {
            var first = "";
            var second = "";
            var state = MapCityStore.Current.State;
            if (done)
            {
                first = _freeNeighbours.Length >= 2 ? _freeNeighbours[0] : "";
                second = _freeNeighbours.Length >= 2 ? _freeNeighbours[1] : "";
            }
            else if (CityOpen && state != null)
                state.TryFreeNeighbours(MapCities.All[_selected].Id, out first, out second);
            _previewFirst = done ? "" : first;
            _previewSecond = done ? "" : second;
            if (_markers != null)
                _markers.SetPreview(first, second);
        }

        void PaintRows()
        {
            if (_rows == null)
                return;
            for (var i = 0; i < _rows.Length; i++)
            {
                var name = MapCities.Name(MapCities.All[i], LocaleService.CurrentCode);
                if (_rowNames[i].text == name && _rowTags[i].rectTransform.sizeDelta.x > 0f && _taggedUnit == _unit && _taggedWidth == _layout.ColumnWidth)
                    continue;
                _rowNames[i].text = name;
                _rowPlates[i].text = MapCities.All[i].Plate;
                if (_layout.PointPixels > 0f)
                    PlaceTag(_rowTags[i], _rowPlates[i], _rowNames[i], MapHeadquartersLayout.NameTop, _layout.ColumnWidth - 10f, UiType.Body);
            }

            _taggedUnit = _unit;
            _taggedWidth = _layout.ColumnWidth;
            PaintSelection();
        }

        float _taggedUnit;
        float _taggedWidth;

        /// <summary>
        /// The dark tag at a picture's upper left: the plate (when there is one) in a quiet ink, then the name; as wide as
        /// its words, never wider than <paramref name="room"/> points (the name steps down to the least size).
        /// </summary>
        void PlaceTag(Image tag, Text plate, Text name, float top, float room, UiTextStyle style)
        {
            const float pad = 6f;
            var u = _unit;
            var x = pad;
            if (plate != null)
            {
                plate.fontSize = UiType.BadgeStrong.FontSize(u);
                var plateWidth = MapTextFit.Width(plate, plate.text) / u + 1f;
                MapPackWidgets.Put(plate.rectTransform, x, 0f, plateWidth, MapHeadquartersLayout.NameHeight, u);
                x += plateWidth + 5f;
            }

            name.fontSize = style.FontSize(u);
            var wide = Mathf.Min(room - x - pad, MapTextFit.Width(name, name.text) / u + 1.5f);
            MapPackWidgets.Put(name.rectTransform, x, 0f, wide, MapHeadquartersLayout.NameHeight, u);
            MapPackWidgets.FitLine(name, style.FontSize(u), UiType.MinPoints, u);
            MapPackWidgets.Put(tag.rectTransform, 5f, top, x + wide + pad, MapHeadquartersLayout.NameHeight, u);
            UiShapes.Round(tag, UiShapes.Fill(), UiMetrics.RadiusBadge * u);
        }

        void PaintSelection()
        {
            if (_rowFills == null)
                return;
            // The job cards' chosen picture: a cyan line round it, and a breath of cyan over it.
            for (var i = 0; i < _rowFills.Length; i++)
            {
                var selected = i == _selected;
                _rowFills[i].color = selected ? MapHudPalette.CyanFill : OverlayWidgets.Clear;
                _rowLines[i].color = selected ? MapHudPalette.Cyan : MapHudPalette.LineQuiet;
                _rowLines[i].sprite = UiShapes.Line(UiMetrics.RadiusCard, selected ? 2f : UiMetrics.LineWidth);
            }
        }

        static void SetLabel(Button button, string text)
        {
            var face = button.GetComponent<UiButtonFace>();
            if (face != null && face.Label != null)
                face.Label.text = text;
        }

        static void SetActive(GameObject item, bool active)
        {
            if (item.activeSelf != active)
                item.SetActive(active);
        }

        void OnSearch(string _)
        {
            ApplyFilter();
            // A new search starts at its first match; a cleared one goes back to the chosen city.
            _scroll.StopMovement();
            _content.anchoredPosition = Vector2.zero;
            if (_selected >= 0)
                ScrollIntoView(_selected);
            ShowReadableRows();
            Paint();
        }

        void ApplyFilter()
        {
            if (_order == null)
                _order = MapHeadquartersList.Order(LocaleService.CurrentCode);
            MapHeadquartersList.Filter(_order, _search != null ? _search.text : string.Empty, LocaleService.CurrentCode, _shown);
            PlaceRows();
        }

        void PlaceRows()
        {
            if (_rows == null)
                return;
            for (var i = 0; i < _rows.Length; i++)
                SetActive(_rows[i].gameObject, false);
            var row = MapHeadquartersLayout.Row * _unit;
            var gap = MapHeadquartersLayout.Gap * _unit;
            const int columns = MapHeadquartersLayout.Columns;
            var width = _layout.PointPixels > 0f ? _layout.ColumnWidth : 0f;
            for (var i = 0; i < _shown.Count; i++)
            {
                var rect = _rows[_shown[i]];
                SetActive(rect.gameObject, true);
                MapPackWidgets.Put(rect, i % columns * (width + MapHeadquartersLayout.Gap), i / columns * MapHeadquartersLayout.RowStep, width, MapHeadquartersLayout.Row, _unit);
            }

            var lines = (_shown.Count + columns - 1) / columns;
            _content.sizeDelta = new Vector2(0f, Mathf.Max(0f, lines * (row + gap) - gap));
            if (_scroll != null && _content.anchoredPosition.y > ListEnd)
                _content.anchoredPosition = new Vector2(0f, ListEnd);
            ShowReadableRows();
        }

        /// <summary>
        /// Brings the selected row to the top of the list (or as near as the list's end allows; owner, 22 Dec) and stops any
        /// fling, so a tap on the map shows the chosen row. Fit calls it again: a new size or unit moves every row
        /// while the scroll offset stays (owner's Play at 75076f6: Konya chosen, Kütahya and Malatya in view).
        /// </summary>
        void ScrollIntoView(int index)
        {
            var at = _shown.IndexOf(index);
            if (at < 0 || _scroll == null)
                return;
            at /= MapHeadquartersLayout.Columns;
            var step = (MapHeadquartersLayout.Row + MapHeadquartersLayout.Gap) * _unit;
            if (ListView <= 0.5f)
                return;
            _scroll.StopMovement();
            _content.anchoredPosition = new Vector2(0f, Mathf.Clamp(at * step, 0f, ListEnd));
            ShowReadableRows();
        }

        float ListView => ((RectTransform)_scroll.viewport.transform).rect.height;

        float ListEnd => Mathf.Max(0f, _content.sizeDelta.y - ListView);

        /// <summary>
        /// Owner, 22 Dec: the list never rests on a cut row. Once the finger is off and the fling is slow, it eases to
        /// the nearest row's top (or the list's end) in about a tenth of a second.
        /// </summary>
        internal void SettleList(float seconds)
        {
            if (_scroll == null || !_scroll.gameObject.activeInHierarchy || _listDrag.Dragging)
                return;
            var step = MapHeadquartersLayout.RowStep * _unit;
            if (Mathf.Abs(_scroll.velocity.y) > step * SettleRowsPerSecond)
                return;
            var y = _content.anchoredPosition.y;
            var rest = MapHeadquartersLayout.RestAt(y, step, ListEnd);
            if (Mathf.Abs(rest - y) < 0.01f)
                return;
            _scroll.StopMovement();
            _content.anchoredPosition = new Vector2(0f, Mathf.MoveTowards(y, rest, step * SettleRowsPerSecond * seconds));
            ShowReadableRows();
        }

        /// <summary>A row slower than this many rows a second settles, at this speed.</summary>
        const float SettleRowsPerSecond = 5f;

        /// <summary>While the list moves, a row cut so far that its name does not read is not drawn: no nameless strip.</summary>
        void ShowReadableRows()
        {
            if (_rows == null || _scroll == null)
                return;
            var y = _content.anchoredPosition.y;
            var view = ListView;
            var step = MapHeadquartersLayout.RowStep * _unit;
            var name = (MapHeadquartersLayout.NameTop - 0.5f) * _unit;
            var readable = MapHeadquartersLayout.ReadableRow * _unit - 0.5f * _unit;
            for (var i = 0; i < _shown.Count; i++)
            {
                var top = i / MapHeadquartersLayout.Columns * step - y;
                var group = _rowGroups[_shown[i]];
                var alpha = top + name >= 0f && top + Mathf.Min(readable, view) <= view ? 1f : 0f;
                if (group.alpha != alpha)
                {
                    group.alpha = alpha;
                    group.blocksRaycasts = alpha > 0f;
                }
            }

            if (!Application.isPlaying)
                LoadPictures(int.MaxValue);
        }

        /// <summary>
        /// Loads the pictures of the rows in view (and the next one down), at most <paramref name="most"/> at a time;
        /// each comes up softly on its dark plate. A picture that is there costs a flag's look.
        /// </summary>
        void LoadPictures(int most)
        {
            if (_rows == null || _scroll == null || !_scroll.gameObject.activeSelf)
                return;
            var y = _content.anchoredPosition.y;
            var step = MapHeadquartersLayout.RowStep * _unit;
            var end = ListView + step;
            for (var i = 0; i < _shown.Count && most > 0; i++)
            {
                var city = _shown[i];
                var top = i / MapHeadquartersLayout.Columns * step - y;
                if (_rowLoaded[city] || top > end || top + step < 0f)
                    continue;
                _rowLoaded[city] = true;
                most--;
                var texture = MapCityBanners.Get(MapCities.All[city].Id);
                var picture = _rowPictures[city];
                picture.texture = texture;
                picture.enabled = texture != null;
                CropRow(city);
                if (texture == null || !Application.isPlaying)
                    continue;
                picture.canvasRenderer.SetAlpha(0f);
                picture.CrossFadeAlpha(1f, 0.2f, true);
            }
        }

        void CropRow(int city)
        {
            var texture = _rowPictures[city].texture;
            if (texture != null && _layout.PointPixels > 0f)
                _rowPictures[city].uvRect = MapCityBanners.Crop(texture.width, texture.height, _layout.ColumnWidth, MapHeadquartersLayout.Row);
        }

        void OnListMoved(Vector2 _) => ShowReadableRows();

        /// <summary>Knows whether a finger holds the list (the ScrollRect keeps that to itself).</summary>
        sealed class ListDrag : MonoBehaviour, UnityEngine.EventSystems.IBeginDragHandler, UnityEngine.EventSystems.IEndDragHandler
        {
            public bool Dragging { get; private set; }

            public void OnBeginDrag(UnityEngine.EventSystems.PointerEventData data) => Dragging = true;

            public void OnEndDrag(UnityEngine.EventSystems.PointerEventData data) => Dragging = false;

            void OnDisable() => Dragging = false;
        }

        /// <summary>Lays the card out for the screen (the game calls it on open and when the screen changes; tests call it).</summary>
        public void Fit(float screenWidth, float screenHeight, Rect safeArea)
        {
            BuildIfNeeded();
            _fittedScreen = new Vector2Int(Mathf.RoundToInt(screenWidth), Mathf.RoundToInt(screenHeight));
            _fittedSafe = safeArea;
            var scale = CanvasScale();
            var point = Application.isPlaying ? UiScale.Screen(screenHeight) : UiScale.Factor(screenHeight);
            _layout = MapHeadquartersLayout.Evaluate(screenWidth, screenHeight, safeArea, point);
            _unit = point / scale;
            var u = _unit;

            var card = _layout.Card;
            _card.anchorMin = new Vector2(0.5f, 0.5f);
            _card.anchorMax = new Vector2(0.5f, 0.5f);
            _card.pivot = new Vector2(0.5f, 0.5f);
            _card.sizeDelta = card.size / scale;
            _card.anchoredPosition = (card.center - new Vector2(screenWidth, screenHeight) * 0.5f) / scale;
            UiGlass.Refit(_card, UiMetrics.RadiusPanel, UiShapes.PanelShadowOffset, UiShapes.PanelShadowBlur, u);

            var pad = MapHeadquartersLayout.Pad;
            Top(_title.rectTransform, pad, _layout.TitleTop, MapHeadquartersLayout.TitleHeight);
            _title.fontSize = UiType.PanelTitle.FontSize(u);
            Top((RectTransform)_search.transform, pad, _layout.SearchTop, MapHeadquartersLayout.SearchHeight);
            _searchText.fontSize = UiType.Body.FontSize(u);
            _searchHint.fontSize = UiType.Body.FontSize(u);
            var searchIcon = (RectTransform)_search.transform.Find("Icon");
            if (searchIcon != null)
            {
                searchIcon.sizeDelta = new Vector2(UiMetrics.IconRow * u, UiMetrics.IconRow * u);
                searchIcon.anchoredPosition = new Vector2(pad * u, 0f);
            }

            Inset(_searchText.rectTransform, (pad * 2f + UiMetrics.IconRow) * u, pad * u);
            Inset(_searchHint.rectTransform, (pad * 2f + UiMetrics.IconRow) * u, pad * u);
            Top((RectTransform)_scroll.transform, pad, _layout.ListTop, _layout.ListHeight);
            // One wheel notch is one row: less would settle back to where it was.
            _scroll.scrollSensitivity = MapHeadquartersLayout.RowStep * u;
            Top(_empty.rectTransform, pad, _layout.ListTop, UiMetrics.CardHeight);
            _empty.fontSize = UiType.Secondary.FontSize(u);
            // The buttons' faces are drawn at the unit they are built with: build them at this layout's unit.
            _choose = UiButtons.AtUnit(_choose, u);
            _chooseLabel = _choose.GetComponent<UiButtonFace>().Label;
            Top((RectTransform)_choose.transform, pad, _layout.ButtonTop, MapHeadquartersLayout.ButtonHeight);
            UiButtons.FillHeight(_choose);

            for (var i = 0; i < _rows.Length; i++)
            {
                UiShapes.Round(_rowWindows[i], UiShapes.Fill(), UiMetrics.RadiusCard * u);
                UiShapes.Round(_rowFills[i], UiShapes.Fill(), UiMetrics.RadiusCard * u);
                UiShapes.Round(_rowLines[i], _rowLines[i].sprite, UiMetrics.RadiusCard * u);
                CropRow(i);
            }

            PaintRows();
            FitConfirm(screenWidth, screenHeight, scale, u);
            PlaceRows();
            if (_selected >= 0)
                ScrollIntoView(_selected);
            PlaceFace();
        }

        /// <summary>
        /// The free neighbours' two pictures, beside each other: before the choice they say what comes with the city;
        /// on the done card they are lit and, once the city state read after the choice has come (it knows the
        /// headquarters), carry the backend's first delivery bonus for that city. Before that read, or for a paid
        /// bonus, no amount; it is never computed here.
        /// </summary>
        void PaintNeighbours(bool done, bool city)
        {
            var shows = done ? _freeNeighbours.Length >= 2 : city && _previewFirst.Length > 0;
            for (var i = 0; i < 2; i++)
            {
                SetActive(_neighbourCards[i].gameObject, shows);
                if (!shows)
                    continue;
                var id = done ? _freeNeighbours[i] : i == 0 ? _previewFirst : _previewSecond;
                var texture = MapCityBanners.Get(id);
                _neighbourPictures[i].texture = texture;
                _neighbourPictures[i].enabled = texture != null;
                _neighbourPictures[i].color = done ? Color.white : NotYet;
                _neighbourNames[i].text = CityName(id);
                var bonus = done ? NeighbourBonusText(id) : string.Empty;
                _neighbourBonus[i].text = bonus;
                SetActive(_neighbourBonusTags[i].gameObject, bonus.Length > 0);
            }
        }

        /// <summary>"+X bonus" (the first delivery's) from the backend's read after the choice; "" before it or when paid.</summary>
        internal static string NeighbourBonusText(string cityId)
        {
            var cities = MapCityStore.Current;
            if (!cities.HasHeadquarters || !cities.TryGet(cityId, out var terms) || !terms.HasFirstDeliveryBonus || terms.FirstDeliveryBonusPaid)
                return string.Empty;
            var culture = LocaleService.CurrentCulture;
            var money = MapDispatchCopy.Money(terms.FirstDeliveryBonusMinor, cities.Currency, cities.Scale, culture);
            return money.Length > 0 ? MapDispatchCopy.Format(Lookup(OpsContent.JobsCityBonusShort), money, culture) : string.Empty;
        }

        /// <summary>Puts the chosen city's face, or the done card, in its places for what it shows now.</summary>
        void PlaceFace()
        {
            if (!_built || _layout.PointPixels <= 0f)
                return;
            var u = _unit;
            var pad = MapHeadquartersLayout.Pad;
            var inner = _layout.Inner;
            var done = _phase == Phase.Done;
            var two = done || (!Refused && _neighbourCards[0].gameObject.activeSelf);

            // The title gives "Another city" its room.
            var other = (RectTransform)_other.transform;
            var face = _other.GetComponent<UiButtonFace>();
            face.Label.fontSize = UiType.Link.FontSize(u);
            var otherWidth = MapTextFit.Width(face.Label, face.Label.text) / u + 2f;
            other.anchorMin = other.anchorMax = other.pivot = new Vector2(1f, 1f);
            other.anchoredPosition = new Vector2(-pad * u, -_layout.TitleTop * u);
            other.sizeDelta = new Vector2(otherWidth * u, MapHeadquartersLayout.TitleHeight * u);
            face.FitTouch();
            Slot(_title.rectTransform, pad, _layout.TitleTop, CityOpen ? inner - otherWidth - 8f : inner, MapHeadquartersLayout.TitleHeight);
            FitWidth(_title, UiType.PanelTitle.FontSize(u), u);

            if (done)
            {
                // Between the badge and the two pictures.
                var top = _layout.FactsTop(true) + BadgeHang - 6f;
                Top(_body.rectTransform, pad, top, _layout.NeighboursTop - 3f - top);
                _body.fontSize = UiType.Body.FontSize(u);
                if (_body.preferredHeight > _body.rectTransform.rect.height)
                    _body.fontSize = UiType.Secondary.FontSize(u);
            }
            else
            {
                Top(_body.rectTransform, pad, _layout.BodyTop, MapHeadquartersLayout.BodyHeight);
                _body.fontSize = UiType.Label.FontSize(u);
            }

            Top(_status.rectTransform, pad, _layout.StatusTop(two), two ? MapHeadquartersLayout.StatusHeight : MapHeadquartersLayout.RefusalHeight);
            _status.fontSize = UiType.Label.FontSize(u);
            PlaceHero(_hero, _heroPicture, pad, _layout.PictureTop, inner, _layout.PictureHeight(two));
            var tall = _layout.PictureHeight(two);
            const float fade = 46f;
            MapPackWidgets.Put(_heroFade.rectTransform, 0f, tall - fade, inner, fade, u);
            const float nameHeight = 28f;
            const float plate = 30f;
            var nameTop = tall - nameHeight - 5f;
            UiShapes.Round(_heroPlate, UiShapes.Fill(), UiMetrics.RadiusBadge * u);
            _heroPlateText.fontSize = UiType.BadgeStrong.FontSize(u);
            var room = inner - plate - 28f;
            MapPackWidgets.Put(_heroName.rectTransform, 10f, nameTop, room, nameHeight, u);
            FitWidth(_heroName, UiType.CityName.FontSize(u), u);
            var nameWidth = Mathf.Min(room, MapTextFit.Width(_heroName, _heroName.text) / u);
            MapPackWidgets.Put(_heroPlate.rectTransform, 10f + nameWidth + 8f, nameTop + (nameHeight - UiMetrics.BadgeHeight) * 0.5f + 1f, plate, UiMetrics.BadgeHeight, u);

            Centre(_badge, pad + inner * 0.5f, _layout.PictureTop + tall + BadgeHang - BadgeSize * 0.5f, BadgeSize);
            UiGlass.Refit(_badge, BadgeSize * 0.5f, UiShapes.ChipShadowOffset, UiShapes.ChipShadowBlur, u);
            var sign = (RectTransform)_badge.Find("Icon");
            sign.sizeDelta = new Vector2(UiMetrics.IconTitle * u, UiMetrics.IconTitle * u);

            PlaceFacts(_layout.FactsTop(two), inner);
            for (var i = 0; i < 2; i++)
                PlaceNeighbour(i);
        }

        void PlaceHero(Image window, RawImage picture, float x, float y, float w, float h)
        {
            MapPackWidgets.Put(window.rectTransform, x, y, w, h, _unit);
            UiShapes.Round(window, UiShapes.Fill(), UiMetrics.RadiusCard * _unit);
            var line = window.transform.Find("Line");
            if (line != null)
                UiShapes.Round(line.GetComponent<Image>(), line.GetComponent<Image>().sprite, UiMetrics.RadiusCard * _unit);
            OverlayWidgets.Stretch(picture.rectTransform);
            var texture = picture.texture;
            if (texture != null)
                picture.uvRect = MapCityBanners.Crop(texture.width, texture.height, w, h);
        }

        void Centre(RectTransform rect, float x, float y, float size)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(size * _unit, size * _unit);
            rect.anchoredPosition = new Vector2(x * _unit, -y * _unit);
        }

        /// <summary>"Known for", then the dry and the cold cargo, each behind its sign; without room for all, the words before them go first.</summary>
        void PlaceFacts(float top, float inner)
        {
            if (!_facts.gameObject.activeSelf)
                return;
            const float icon = UiMetrics.IconRow;
            const float toText = 5f;
            const float between = 14f;
            const float h = MapHeadquartersLayout.FactsHeight;
            var u = _unit;
            Top(_facts, MapHeadquartersLayout.Pad, top, h);
            _factsTitle.fontSize = UiType.Label.FontSize(u);
            var title = MapTextFit.Width(_factsTitle, _factsTitle.text) / u + 1f;
            float dry = 0f, cold = 0f;
            var signs = icon * 2f + toText * 2f + between;
            for (var size = UiType.Secondary.FontSize(u); ; size--)
            {
                _dry.fontSize = size;
                _cold.fontSize = size;
                dry = MapTextFit.Width(_dry, _dry.text) / u + 1f;
                cold = MapTextFit.Width(_cold, _cold.text) / u + 1f;
                if (signs + dry + cold <= inner || size <= Mathf.RoundToInt(UiType.MinPoints * u))
                    break;
            }

            var says = title + between + signs + dry + cold <= inner;
            SetActive(_factsTitle.gameObject, says);
            var x = 0f;
            if (says)
            {
                MapPackWidgets.Put(_factsTitle.rectTransform, 0f, 0f, title, h, u);
                x = title + between;
            }

            MapPackWidgets.Put((RectTransform)_dryIcon.transform, x, (h - icon) * 0.5f, icon, icon, u);
            x += icon + toText;
            MapPackWidgets.Put(_dry.rectTransform, x, 0f, dry, h, u);
            x += dry + between;
            MapPackWidgets.Put((RectTransform)_coldIcon.transform, x, (h - icon) * 0.5f, icon, icon, u);
            x += icon + toText;
            MapPackWidgets.Put(_cold.rectTransform, x, 0f, cold, h, u);
        }

        void PlaceNeighbour(int index)
        {
            var card = _neighbourCards[index];
            if (!card.gameObject.activeSelf)
                return;
            var u = _unit;
            var w = _layout.ColumnWidth;
            const float h = MapHeadquartersLayout.NeighbourHeight;
            MapPackWidgets.Put(card, MapHeadquartersLayout.Pad + index * (w + MapHeadquartersLayout.Gap), _layout.NeighboursTop, w, h, u);
            PlaceHero(_neighbourWindows[index], _neighbourPictures[index], 0f, 0f, w, h);
            var line = card.Find("Line").GetComponent<Image>();
            UiShapes.Round(line, line.sprite, UiMetrics.RadiusCard * u);
            PlaceTag(_neighbourTags[index], null, _neighbourNames[index], 4f, w - 10f, UiType.Body);
            if (_neighbourBonusTags[index].gameObject.activeSelf)
                PlaceTag(_neighbourBonusTags[index], null, _neighbourBonus[index], h - MapHeadquartersLayout.NameHeight - 4f, w - 10f, UiType.BadgeStrong);
        }

        /// <summary>The style's size, smaller only as far as the line needs to fit its box's width, never under 12 pt.</summary>
        internal static void FitWidth(Text text, int size, float u)
        {
            var floor = Mathf.Min(size, Mathf.Max(1, Mathf.RoundToInt(UiType.MinPoints * u)));
            var width = text.rectTransform.rect.width;
            text.fontSize = size;
            while (text.fontSize > floor && width > 0f && text.preferredWidth > width)
                text.fontSize--;
        }

        void FitConfirm(float screenWidth, float screenHeight, float scale, float u)
        {
            OverlayWidgets.Stretch(_confirm);
            // The city's picture on the left, what the choice means and the two buttons beside it.
            const float words = 300f;
            const float widest = 170f;
            const float least = 96f;
            const float body = 52f;
            var pad = MapHeadquartersLayout.Pad;
            var gap = MapHeadquartersLayout.Gap;
            var width = Mathf.Min(560f, screenWidth / scale / u * 0.88f);
            var picture = Mathf.Clamp(width - pad * 2f - gap * 2f - words, 0f, widest);
            if (picture < least)
                picture = 0f;
            var left = picture > 0f ? pad + picture + gap * 2f : pad;
            var column = width - left - pad;
            _confirmFree.fontSize = UiType.Label.FontSize(u);
            var free = 0f;
            if (_previewFirst.Length > 0)
                free = MapTextFit.Width(_confirmFree, _confirmFree.text) / u + 1f > column ? 32f : FreeHeight;
            var height = pad * 2f + MapHeadquartersLayout.TitleHeight + body + free + UiMetrics.ActionHeight + gap;
            _confirmCard.anchorMin = new Vector2(0.5f, 0.5f);
            _confirmCard.anchorMax = new Vector2(0.5f, 0.5f);
            _confirmCard.pivot = new Vector2(0.5f, 0.5f);
            _confirmCard.sizeDelta = new Vector2(width * u, height * u);
            _confirmCard.anchoredPosition = Vector2.zero;
            UiGlass.Refit(_confirmCard, UiMetrics.RadiusPanel, UiShapes.PanelShadowOffset, UiShapes.PanelShadowBlur, u);
            SetActive(_confirmWindow.gameObject, picture > 0f);
            if (picture > 0f)
            {
                PlaceHero(_confirmWindow, _confirmPicture, pad, pad, picture, height - pad * 2f);
                if (_selected >= 0 && _confirmPicture.texture is Texture2D texture)
                    _confirmPicture.uvRect = MapPackWidgets.CityPart(MapCities.All[_selected].Id, texture, (height - pad * 2f) / picture);
            }

            Slot(_confirmTitle.rectTransform, left, pad, column, MapHeadquartersLayout.TitleHeight);
            FitWidth(_confirmTitle, UiType.PanelTitle.FontSize(u), u);
            Slot(_confirmBody.rectTransform, left, pad + MapHeadquartersLayout.TitleHeight + 2f, column, body - 2f);
            _confirmBody.fontSize = UiType.Body.FontSize(u);
            Slot(_confirmFree.rectTransform, left, pad + MapHeadquartersLayout.TitleHeight + body, column, free);
            var buttonsTop = pad + MapHeadquartersLayout.TitleHeight + body + free + gap;
            var half = (column - pad) * 0.5f;
            _confirmNo = UiButtons.AtUnit(_confirmNo, u);
            _confirmYes = UiButtons.AtUnit(_confirmYes, u);
            Slot((RectTransform)_confirmNo.transform, left, buttonsTop, half, UiMetrics.ActionHeight);
            Slot((RectTransform)_confirmYes.transform, left + pad + half, buttonsTop, half, UiMetrics.ActionHeight);
            UiButtons.FillHeight(_confirmNo);
            UiButtons.FillHeight(_confirmYes);
        }

        /// <summary>Places <paramref name="rect"/> across the card less its padding, <paramref name="top"/> points from the top.</summary>
        void Top(RectTransform rect, float pad, float top, float height)
        {
            var u = _unit;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(pad * u, -(top + height) * u);
            rect.offsetMax = new Vector2(-pad * u, -top * u);
        }

        void Slot(RectTransform rect, float left, float top, float width, float height)
        {
            var u = _unit;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(width * u, height * u);
            rect.anchoredPosition = new Vector2(left * u, -top * u);
        }

        void BuildIfNeeded()
        {
            if (_built)
                return;
            _built = true;
            var root = (RectTransform)transform;
            OverlayWidgets.Stretch(root);
            // The map stays in view and takes taps (a city on the map selects it); only the card takes touches.
            var backdrop = GetComponent<Image>();
            if (backdrop != null)
            {
                backdrop.color = OverlayWidgets.Clear;
                backdrop.raycastTarget = false;
            }

            const float u = 1f;
            _card = UiGlass.Panel(root, CardName, u, out var fill);
            MapPanelCover.Mark(_card);
            fill.raycastTarget = true;
            fill.color = OverlayWidgets.OpaqueCard;
            _cardFill = fill;
            _title = UiGlass.Label(_card, "Title", UiType.PanelTitle, u);
            _body = UiGlass.Label(_card, "Body", UiType.Label, u);
            _body.horizontalOverflow = HorizontalWrapMode.Wrap;
            _body.verticalOverflow = VerticalWrapMode.Truncate;
            _body.alignment = TextAnchor.UpperLeft;

            var searchFace = UiGlass.Card(_card, SearchName, u, out var searchFill);
            searchFill.raycastTarget = true;
            _searchText = UiGlass.Label(searchFace, "Text", UiType.Body, u);
            _searchText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _searchHint = UiGlass.Label(searchFace, "Hint", UiType.Body, u);
            _searchHint.color = MapHudPalette.InkMuted;
            var searchIcon = UiGlass.Icon(searchFace, "Icon", UiIcons.Pin, UiMetrics.IconRow, MapHudPalette.InkMuted, u);
            var iconRect = (RectTransform)searchIcon.transform;
            iconRect.anchorMin = new Vector2(0f, 0.5f);
            iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.anchoredPosition = new Vector2(8f, 0f);
            Inset(_searchText.rectTransform, 34f, 8f);
            Inset(_searchHint.rectTransform, 34f, 8f);
            _search = searchFace.gameObject.AddComponent<InputField>();
            _search.targetGraphic = searchFill;
            _search.textComponent = _searchText;
            _search.placeholder = _searchHint;
            _search.lineType = InputField.LineType.SingleLine;
            _search.characterLimit = 24;
            _search.contentType = InputField.ContentType.Standard;
            _search.keyboardType = TouchScreenKeyboardType.Default;
            _search.onValueChanged.AddListener(OnSearch);

            var scrollRect = OverlayWidgets.Node(_card, ListName);
            _scroll = scrollRect.gameObject.AddComponent<ScrollRect>();
            var viewport = OverlayWidgets.Node(scrollRect, "Viewport");
            OverlayWidgets.Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            var viewportHit = viewport.gameObject.AddComponent<Image>();
            viewportHit.color = OverlayWidgets.Clear;
            _content = OverlayWidgets.Node(viewport, "Content");
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.offsetMin = Vector2.zero;
            _content.offsetMax = Vector2.zero;
            _scroll.viewport = viewport;
            _scroll.content = _content;
            _scroll.horizontal = false;
            _scroll.vertical = true;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.onValueChanged.AddListener(OnListMoved);
            _listDrag = scrollRect.gameObject.AddComponent<ListDrag>();

            var cities = MapCities.All;
            _rows = new RectTransform[cities.Length];
            _rowGroups = new CanvasGroup[cities.Length];
            _rowWindows = new Image[cities.Length];
            _rowPictures = new RawImage[cities.Length];
            _rowLoaded = new bool[cities.Length];
            _rowFills = new Image[cities.Length];
            _rowTags = new Image[cities.Length];
            _rowNames = new Text[cities.Length];
            _rowPlates = new Text[cities.Length];
            _rowLines = new Image[cities.Length];
            for (var i = 0; i < cities.Length; i++)
            {
                var row = OverlayWidgets.Node(_content, RowPrefix + cities[i].Id);
                _rows[i] = row;
                _rowGroups[i] = row.gameObject.AddComponent<CanvasGroup>();
                _rowWindows[i] = PictureWindow(row, u, out _rowPictures[i]);
                OverlayWidgets.Stretch(_rowWindows[i].rectTransform);
                OverlayWidgets.Stretch(_rowPictures[i].rectTransform);
                var veil = OverlayWidgets.Image(row, "Fill", OverlayWidgets.Clear, false, true);
                OverlayWidgets.Stretch(veil.rectTransform);
                UiShapes.Round(veil, UiShapes.Fill(), UiMetrics.RadiusCard * u);
                _rowFills[i] = veil;
                _rowTags[i] = Tag(row, "Tag", u, out _rowNames[i]);
                _rowPlates[i] = UiGlass.Label(_rowTags[i].transform, "Plate", UiType.BadgeStrong, u);
                _rowPlates[i].color = MapHudPalette.InkSecondary;
                _rowLines[i] = UiGlass.Outline(row, MapHudPalette.LineQuiet, UiMetrics.RadiusCard, UiMetrics.LineWidth, u);
                var id = cities[i].Id;
                MapPackWidgets.Tappable(row, veil, () => Select(id));
            }

            _empty = UiGlass.Label(_card, "Empty", UiType.Secondary, u);
            _hero = PictureWindow(_card, u, out _heroPicture);
            _hero.name = "City";
            _heroFade = OverlayWidgets.Image(_hero.transform, "Fade", Color.white, false, false);
            var ground = OverlayWidgets.OpaqueCard;
            var clear = ground;
            clear.a = 0f;
            _heroFade.gameObject.AddComponent<UiVerticalGradient>().Set(clear, ground);
            _heroPlate = OverlayWidgets.Image(_hero.transform, "Plate", new Color(1f, 1f, 1f, 0.2f), false, false);
            _heroPlateText = UiGlass.Label(_heroPlate.transform, "Text", UiType.BadgeStrong, u);
            _heroPlateText.alignment = TextAnchor.MiddleCenter;
            OverlayWidgets.Stretch(_heroPlateText.rectTransform);
            _heroName = UiGlass.Label(_hero.transform, "Name", UiType.CityName, u);
            _facts = OverlayWidgets.Node(_card, "KnownFor");
            _factsTitle = UiGlass.Label(_facts, "Title", UiType.Label, u);
            _dryIcon = UiGlass.Icon(_facts, "DryIcon", UiIcons.StaffWorker, UiMetrics.IconRow, MapHudPalette.InkSecondary, u);
            _dry = UiGlass.Label(_facts, "Dry", UiType.Secondary, u);
            _coldIcon = UiGlass.Icon(_facts, "ColdIcon", UiIcons.ColdChain, UiMetrics.IconRow, MapHudPalette.Cyan, u);
            _cold = UiGlass.Label(_facts, "Cold", UiType.Secondary, u);
            _dry.color = _cold.color = MapHudPalette.Ink;
            for (var i = 0; i < 2; i++)
            {
                var neighbour = OverlayWidgets.Node(_card, NeighbourPrefix + i);
                _neighbourCards[i] = neighbour;
                _neighbourWindows[i] = PictureWindow(neighbour, u, out _neighbourPictures[i]);
                _neighbourTags[i] = Tag(neighbour, "Tag", u, out _neighbourNames[i]);
                _neighbourBonusTags[i] = Tag(neighbour, "BonusTag", u, out _neighbourBonus[i]);
                _neighbourBonus[i].name = "Bonus";
                _neighbourBonus[i].color = MapHudPalette.Amber;
                UiGlass.Outline(neighbour, MapHudPalette.CyanLine, UiMetrics.RadiusCard, UiMetrics.LineWidth, u);
                neighbour.gameObject.SetActive(false);
            }

            _badge = UiGlass.Chip(_card, "HomeBadge", u, BadgeSize * 0.5f, out var badgeFill);
            badgeFill.raycastTarget = false;
            badgeFill.color = OverlayWidgets.OpaqueCard;
            UiGlass.Icon(_badge, "Icon", UiIcons.City, UiMetrics.IconTitle, MapHudPalette.Amber, u);
            _other = UiButtons.Link(_card, OtherName, u);
            _other.onClick.AddListener(ShowList);
            _other.GetComponent<UiButtonFace>().Label.alignment = TextAnchor.MiddleRight;

            _status = UiGlass.Label(_card, "Status", UiType.Label, u);
            _status.color = MapHudPalette.Warn;
            _status.horizontalOverflow = HorizontalWrapMode.Wrap;
            _status.verticalOverflow = VerticalWrapMode.Truncate;
            _choose = UiButtons.Primary(_card, ChooseName, u);
            _choose.onClick.AddListener(Choose);
            _chooseLabel = _choose.GetComponent<UiButtonFace>().Label;

            _confirm = OverlayWidgets.Node(root, ConfirmName);
            var dim = _confirm.gameObject.AddComponent<Image>();
            dim.color = OverlayWidgets.Dim;
            dim.raycastTarget = true;
            _confirmCard = UiGlass.Panel(_confirm, "Card", u, out var confirmFill);
            confirmFill.raycastTarget = true;
            confirmFill.color = OverlayWidgets.OpaqueCard;
            _confirmFill = confirmFill;
            _confirmWindow = PictureWindow(_confirmCard, u, out _confirmPicture);
            _confirmTitle = UiGlass.Label(_confirmCard, "Title", UiType.PanelTitle, u);
            _confirmBody = UiGlass.Label(_confirmCard, "Body", UiType.Body, u);
            _confirmBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            _confirmBody.verticalOverflow = VerticalWrapMode.Truncate;
            _confirmBody.alignment = TextAnchor.UpperLeft;
            _confirmFree = UiGlass.Label(_confirmCard, "Free", UiType.Label, u);
            _confirmFree.color = MapHudPalette.Cyan;
            _confirmFree.alignment = TextAnchor.MiddleLeft;
            _confirmFree.horizontalOverflow = HorizontalWrapMode.Wrap;
            _confirmFree.gameObject.SetActive(false);
            _confirmNo = UiButtons.Secondary(_confirmCard, ConfirmNoName, u);
            _confirmNo.onClick.AddListener(Back);
            _confirmYes = UiButtons.Primary(_confirmCard, ConfirmYesName, u);
            _confirmYes.onClick.AddListener(Confirm);
            _confirm.gameObject.SetActive(false);

            _celebration = UiCelebration.Attach(root);
            UiPanelFade.Attach(gameObject);
            _order = MapHeadquartersList.Order(LocaleService.CurrentCode);
            ApplyFilter();
        }

        /// <summary>A rounded window with a city's picture in it (<see cref="PlaceHero"/> sizes and crops it).</summary>
        static Image PictureWindow(Transform parent, float unit, out RawImage picture)
        {
            var window = MapPackWidgets.Window(parent, "Window", 0f, 0f, 1f, 1f, UiMetrics.RadiusCard, MapPackWidgets.Base, unit);
            picture = MapPackWidgets.Picture(window, "Picture", null, 0f, 0f, 1f, 1f, MapCityBanners.FocusX, 0.5f, unit);
            return window.GetComponent<Image>();
        }

        /// <summary>The dark tag over a picture with its one line (<see cref="PlaceTag"/> sizes it to its words).</summary>
        static Image Tag(Transform parent, string name, float unit, out Text label)
        {
            var tag = OverlayWidgets.Image(parent, name, TagPlate, false, false);
            UiShapes.Round(tag, UiShapes.Fill(), UiMetrics.RadiusBadge * unit);
            label = UiGlass.Label(tag.transform, "Name", UiType.CardTitleStrong, unit);
            return tag;
        }

        static void Inset(RectTransform rect, float left, float right)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, 0f);
            rect.offsetMax = new Vector2(-right, 0f);
        }
    }
}
