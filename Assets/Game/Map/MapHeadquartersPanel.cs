using System;
using System.Collections.Generic;
using LogistiCore.Backend;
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
    /// in alphabetical order. A tap on a row, or on a city on the map, selects it and centres the map on it. The one
    /// primary button ("Make Nevşehir my HQ") opens an irreversible confirmation; its Confirm sends
    /// <c>selectHeadquarters</c> once (<see cref="MapCityCommands"/>: one intent per tap, never retried, behind
    /// LIVE_HOLD). On success the card names the headquarters and the two free neighbours from the backend's result
    /// and "Continue" closes it. The client neither computes the free neighbours nor opens a city: the city state is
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

        /// <summary>A free neighbour's card on the done card: its icon, in points.</summary>
        public const float NeighbourIcon = 20f;

        /// <summary>The smallest a neighbour card gets on a short card (two lines of copy still fit).</summary>
        public const float NeighbourMinHeight = 36f;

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
        Image[] _rowFills;
        Text[] _rowNames;
        Text[] _rowPlates;
        // City character: the cargo each city is known for, from the city read, and what the labels were painted from
        // (81 rows are written again only for a new read or language).
        Text[] _rowTypical;
        int _typicalVersion = -1;
        string _typicalCode;
        float _typicalBottom;
        const float RowTextGap = 8f;
        int[] _order;
        int _selected = -1;
        Phase _phase;
        bool _built;
        string _painted;
        string _statusKey = string.Empty;
        string[] _freeNeighbours = new string[0];
        // Akış 7: the selected city's two free neighbours from the backend's preview ("" without one).
        string _previewFirst = "";
        string _previewSecond = "";
        int _cityVersion = -1;
        bool _confirmFreeShown;
        const float FreeHeight = 20f;
        readonly RectTransform[] _neighbourCards = new RectTransform[2];
        readonly Image[] _neighbourIcons = new Image[2];
        readonly Text[] _neighbourNames = new Text[2];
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

        /// <summary>Akış 7: the free-neighbour line under the list ("" without the backend's preview).</summary>
        public string PreviewText => _status != null && _statusKey.Length == 0 && _previewFirst.Length > 0 ? _status.text : string.Empty;

        /// <summary>Akış 7: the same line in the confirmation ("" without one).</summary>
        public string ConfirmFreeText => _confirmFree != null && _confirmFree.gameObject.activeSelf ? _confirmFree.text : string.Empty;

        internal Text StatusLabel => _status;
        internal RectTransform NeighbourCard(int index) => index >= 0 && index < 2 ? _neighbourCards[index] : null;
        internal Image NeighbourIconImage(int index) => index >= 0 && index < 2 ? _neighbourIcons[index] : null;
        internal Text NeighbourName(int index) => index >= 0 && index < 2 ? _neighbourNames[index] : null;
        internal Text NeighbourBonus(int index) => index >= 0 && index < 2 ? _neighbourBonus[index] : null;
        internal Text BodyLabel => _body;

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

        /// <summary>The row's typical cargo names (tests read them), or null.</summary>
        internal Text RowTypical(string cityId)
        {
            var i = MapCities.IndexOf(cityId);
            return i >= 0 && _rowTypical != null ? _rowTypical[i] : null;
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
                _open = this;
                HookMarkers();
                Fit(Screen.width, Screen.height, Screen.safeArea);
                Paint();
            }
            else if (_open == this)
            {
                _open = null;
                ClearMapPreview();
                UnhookMarkers();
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
            }
        }

        void UnhookMarkers()
        {
            if (_markers != null)
                _markers.SelectionChanged -= OnMapSelection;
        }

        void OnMapSelection()
        {
            if (_phase != Phase.Choosing || _markers == null)
                return;
            var id = _markers.SelectedId;
            if (!string.IsNullOrEmpty(id))
                Select(id, false);
            // Akış-2 (2): a tap on the map frames the city and its neighbours too (the city itself is already in view).
            if (!string.IsNullOrEmpty(id) && _selected >= 0 && MapCities.All[_selected].Id == id)
                FocusMap(_selected);
        }

        /// <summary>Selects <paramref name="cityId"/> (a row's or the map's tap): the row lights up and comes into view.</summary>
        public void Select(string cityId, bool focusMap = true)
        {
            if (_phase != Phase.Choosing)
                return;
            var index = MapCities.IndexOf(cityId);
            if (index < 0)
                return;
            _selected = index;
            _statusKey = string.Empty;
            if (!_shown.Contains(index) && _search != null && _search.text.Length > 0)
            {
                _search.SetTextWithoutNotify(string.Empty);
                ApplyFilter();
            }

            PaintSelection();
            ScrollIntoView(index);
            Paint();
            if (focusMap)
                FocusMap(index);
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
            var window = MapHeadquartersLayout.MapWindow(Screen.width, Screen.height, Screen.safeArea, UiScale.Screen(Screen.height));
            rig.FramePoints(_framePoints, count, window);
        }

        readonly Vector2[] _framePoints = new Vector2[3];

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
            ReadPreview(done);
            if (done)
            {
                var hq = _selected >= 0 ? MapCities.All[_selected].Id : string.Empty;
                _title.text = OverlayWidgets.Format(Lookup(OpsContent.HqDoneTitle), CityName(hq));
                _body.text = _freeNeighbours.Length >= 2
                    ? OverlayWidgets.Format(Lookup(OpsContent.HqDoneBody), CityName(_freeNeighbours[0]), CityName(_freeNeighbours[1]))
                    : Lookup(OpsContent.HqDoneBodyNone);
            }
            else
            {
                _title.text = Lookup(OpsContent.HqTitle);
                _body.text = Lookup(OpsContent.HqBody);
            }

            PaintNeighbours(done);

            // The done card says what opened in the list's place, so it shows the body whatever the layout.
            SetActive(_body.gameObject, done || _layout.ShowsBody);
            SetActive(_search.gameObject, !done);
            SetActive(_scroll.gameObject, !done);
            _searchHint.text = Lookup(OpsContent.HqSearch);
            _empty.text = Lookup(OpsContent.HqNone);
            SetActive(_empty.gameObject, !done && _shown.Count == 0);
            _chooseLabel.text = done
                ? Lookup(OpsContent.HqContinue)
                : _selected >= 0 ? OverlayWidgets.Format(Lookup(OpsContent.HqChoose), SelectedName) : Lookup(OpsContent.HqPick);
            var ready = done || (_phase == Phase.Choosing && _selected >= 0);
            var face = _choose.GetComponent<UiButtonFace>();
            // Off it looks off: its own words ("Pick a city") say what is missing.
            if (ready)
                face.Enable();
            else
                face.Disable(string.Empty);
            // A status (a refusal, "sending") wins the slot; else the selected city's free neighbours (Akış 7).
            var free = _previewFirst.Length > 0
                ? OverlayWidgets.Format(Lookup(OpsContent.HqFreePreview), CityName(_previewFirst), CityName(_previewSecond))
                : string.Empty;
            _status.text = _statusKey.Length > 0 ? Lookup(_statusKey) : free;
            _status.color = _statusKey.Length > 0 ? MapHudPalette.Warn : MapHudPalette.Cyan;
            var confirming = _phase == Phase.Confirming || _phase == Phase.Sending;
            _confirmFree.text = free;
            SetActive(_confirmFree.gameObject, confirming && free.Length > 0);
            if (_confirmFreeShown != (free.Length > 0) && _fittedScreen.x > 0)
            {
                _confirmFreeShown = free.Length > 0;
                var canvas = GetComponentInParent<Canvas>();
                var scale = canvas != null && canvas.rootCanvas.scaleFactor > 0.0001f ? canvas.rootCanvas.scaleFactor : 1f;
                FitConfirm(_fittedScreen.x, _fittedScreen.y, scale, _unit);
            }
            SetActive(_confirm.gameObject, confirming);
            if (confirming)
            {
                _confirm.SetAsLastSibling();
                _confirmTitle.text = OverlayWidgets.Format(Lookup(OpsContent.HqConfirmTitle), SelectedName);
                _confirmBody.text = _phase == Phase.Sending ? Lookup(OpsContent.HqBusy) : OverlayWidgets.Format(Lookup(OpsContent.HqConfirmBody), SelectedName);
                _confirmYes.interactable = _phase == Phase.Confirming;
                _confirmNo.interactable = _phase == Phase.Confirming;
                SetLabel(_confirmYes, Lookup(OpsContent.HqConfirmYes));
                SetLabel(_confirmNo, Lookup(OpsContent.HqConfirmNo));
            }

            PaintRows();
            PlaceDoneBody(done);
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
            if (!done && _selected >= 0 && state != null)
                state.TryFreeNeighbours(MapCities.All[_selected].Id, out first, out second);
            _previewFirst = first;
            _previewSecond = second;
            if (_markers != null)
                _markers.SetPreview(first, second);
        }

        void PaintRows()
        {
            if (_rows == null)
                return;
            for (var i = 0; i < _rows.Length; i++)
            {
                _rowNames[i].text = MapCities.Name(MapCities.All[i], LocaleService.CurrentCode);
                _rowPlates[i].text = MapCities.All[i].Plate;
            }

            PaintTypical();
            PaintSelection();
        }

        /// <summary>
        /// City character: at the right of each row the dry and the cold cargo the city is known for, the city read's
        /// (§7 typicalCargoIds). A row without it keeps its name alone.
        /// </summary>
        void PaintTypical()
        {
            var code = LocaleService.CurrentCode;
            if (_typicalVersion == MapCityStore.Version && _typicalCode == code)
                return;
            // Not taken as painted while the text table is still loading: the next Paint asks again.
            if (!string.IsNullOrEmpty(Lookup(OpsContent.CityTypicalTitle)))
            {
                _typicalVersion = MapCityStore.Version;
                _typicalCode = code;
            }

            var cities = MapCityStore.Current;
            for (var i = 0; i < _rowTypical.Length; i++)
            {
                _rowTypical[i].text = MapCargoCopy.TryTypical(cities, MapCities.All[i].Id, Lookup, out var dry, out var cold)
                    ? dry + "\n" + cold
                    : string.Empty;
            }

            FitTypical();
        }

        /// <summary>
        /// The two names one under the other, right-aligned, beside the city's name. Never cut and never over the
        /// name: a row without room for them (no city today) shows its name alone.
        /// </summary>
        void FitTypical()
        {
            if (_rowTypical == null || _layout.PointPixels <= 0f)
                return;
            var u = _unit;
            var pad = MapHeadquartersLayout.Pad;
            var lines = LineOf(UiType.Label) * 2f;
            var top = (MapHeadquartersLayout.Row - lines) * 0.5f;
            _typicalBottom = top + lines;
            for (var i = 0; i < _rowTypical.Length; i++)
            {
                var typical = _rowTypical[i];
                typical.fontSize = UiType.Label.FontSize(u);
                var shows = typical.text.Length > 0;
                var width = 0f;
                if (shows)
                {
                    width = Mathf.Ceil(typical.preferredWidth) + 1f;
                    var room = _rowNames[i].rectTransform.rect.width - MapTextFit.Width(_rowNames[i], _rowNames[i].text);
                    shows = width + RowTextGap * u <= room;
                }

                SetActive(typical.gameObject, shows);
                if (!shows)
                    continue;
                var rect = typical.rectTransform;
                rect.anchorMin = new Vector2(1f, 1f);
                rect.anchorMax = new Vector2(1f, 1f);
                rect.pivot = new Vector2(1f, 1f);
                rect.sizeDelta = new Vector2(width, lines * u);
                rect.anchoredPosition = new Vector2(-pad * u, -top * u);
            }

            ShowReadableRows();
        }

        void PaintSelection()
        {
            if (_rowFills == null)
                return;
            // Fleet's selected card: the cyan fill and a cyan outline (the fill alone hardly shows on the glass).
            for (var i = 0; i < _rowFills.Length; i++)
            {
                var selected = i == _selected;
                _rowFills[i].color = selected ? MapHudPalette.CyanFill : MapHudPalette.CardGlass;
                if (_rowLines != null && _rowLines[i] != null)
                    _rowLines[i].color = selected ? MapHudPalette.Cyan : MapHudPalette.LineQuiet;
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
            for (var i = 0; i < _shown.Count; i++)
            {
                var rect = _rows[_shown[i]];
                SetActive(rect.gameObject, true);
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(1f, 1f);
                rect.pivot = new Vector2(0.5f, 1f);
                rect.offsetMin = new Vector2(0f, -(i * (row + gap) + row));
                rect.offsetMax = new Vector2(0f, -(i * (row + gap)));
            }

            _content.sizeDelta = new Vector2(0f, Mathf.Max(0f, _shown.Count * (row + gap) - gap));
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

        /// <summary>
        /// While the list moves, a row cut so far that its name does not read is not drawn: no nameless strip. The
        /// same for the row's typical cargo: its two lines show once both are above the list's lower edge.
        /// </summary>
        void ShowReadableRows()
        {
            if (_rows == null || _scroll == null)
                return;
            var y = _content.anchoredPosition.y;
            var view = ListView;
            var step = MapHeadquartersLayout.RowStep * _unit;
            var row = MapHeadquartersLayout.Row * _unit;
            var least = Mathf.Min(MapHeadquartersLayout.ReadableRow * _unit, view) - 0.5f * _unit;
            for (var i = 0; i < _shown.Count; i++)
            {
                var top = i * step - y;
                var inView = Mathf.Min(top + row, view) - Mathf.Max(top, 0f);
                var group = _rowGroups[_shown[i]];
                var alpha = inView >= least ? 1f : 0f;
                if (group.alpha != alpha)
                {
                    group.alpha = alpha;
                    group.blocksRaycasts = alpha > 0f;
                }

                var typical = _rowTypical[_shown[i]];
                var whole = view - top >= (_typicalBottom - 0.5f) * _unit;
                if (typical.enabled != whole)
                    typical.enabled = whole;
            }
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
            var canvas = GetComponentInParent<Canvas>();
            var scale = canvas != null && canvas.rootCanvas.scaleFactor > 0.0001f ? canvas.rootCanvas.scaleFactor : 1f;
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
            Top(_body.rectTransform, pad, _layout.BodyTop, MapHeadquartersLayout.BodyHeight);
            _body.fontSize = UiType.Label.FontSize(u);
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
            Top(_empty.rectTransform, pad, _layout.ListTop, MapHeadquartersLayout.Row);
            _empty.fontSize = UiType.Secondary.FontSize(u);
            Top(_status.rectTransform, pad, _layout.StatusTop, MapHeadquartersLayout.StatusHeight);
            _status.fontSize = UiType.Label.FontSize(u);
            // The buttons' faces are drawn at the unit they are built with: build them at this layout's unit.
            _choose = UiButtons.AtUnit(_choose, u);
            _chooseLabel = _choose.GetComponent<UiButtonFace>().Label;
            Top((RectTransform)_choose.transform, pad, _layout.ButtonTop, MapHeadquartersLayout.ButtonHeight);
            UiButtons.FillHeight(_choose);

            for (var i = 0; i < _rows.Length; i++)
            {
                var plateWidth = 30f * u;
                var badge = (RectTransform)_rowPlates[i].transform.parent;
                badge.anchorMin = new Vector2(0f, 0.5f);
                badge.anchorMax = new Vector2(0f, 0.5f);
                badge.pivot = new Vector2(0f, 0.5f);
                badge.sizeDelta = new Vector2(plateWidth, UiMetrics.BadgeHeight * u);
                badge.anchoredPosition = new Vector2(pad * u, 0f);
                _rowPlates[i].fontSize = UiType.BadgeStrong.FontSize(u);
                _rowNames[i].fontSize = UiType.CardTitleStrong.FontSize(u);
                var name = _rowNames[i].rectTransform;
                name.anchorMin = new Vector2(0f, 0f);
                name.anchorMax = new Vector2(1f, 1f);
                name.offsetMin = new Vector2(pad * u * 2f + plateWidth, 0f);
                name.offsetMax = new Vector2(-pad * u, 0f);
            }

            FitTypical();

            FitConfirm(screenWidth, screenHeight, scale, u);
            PlaceRows();
            if (_selected >= 0)
                ScrollIntoView(_selected);
            PlaceDoneBody(_phase == Phase.Done);
        }

        /// <summary>
        /// Akış-2 (c): the done card names each free neighbour on its own small card: the city icon, the name and,
        /// once the city state read after the choice has come (it knows the headquarters), "+X first delivery
        /// bonus" with the backend's amount for that city. Before that read, or for a paid bonus, no amount line;
        /// the amount is never computed here.
        /// </summary>
        void PaintNeighbours(bool done)
        {
            var shows = done && _freeNeighbours.Length >= 2;
            for (var i = 0; i < 2; i++)
            {
                SetActive(_neighbourCards[i].gameObject, shows);
                if (!shows)
                    continue;
                _neighbourNames[i].text = CityName(_freeNeighbours[i]);
                var bonus = NeighbourBonusText(_freeNeighbours[i]);
                _neighbourBonus[i].text = bonus;
                SetActive(_neighbourBonus[i].gameObject, bonus.Length > 0);
            }

            PlaceDoneBody(done);
        }

        /// <summary>"+X first delivery bonus" from the backend's read after the choice; "" before it or when paid.</summary>
        internal static string NeighbourBonusText(string cityId)
        {
            var cities = MapCityStore.Current;
            if (!cities.HasHeadquarters || !cities.TryGet(cityId, out var terms) || !terms.HasFirstDeliveryBonus || terms.FirstDeliveryBonusPaid)
                return string.Empty;
            var culture = LocaleService.CurrentCulture;
            var money = MapDispatchCopy.Money(terms.FirstDeliveryBonusMinor, cities.Currency, cities.Scale, culture);
            return money.Length > 0 ? MapDispatchCopy.Format(Lookup(OpsContent.HqNeighbourBonus), money, culture) : string.Empty;
        }

        /// <summary>
        /// The done card's body and, under it, the two neighbour cards (at most <see cref="UiMetrics.CardHeight"/>
        /// each, down to <see cref="NeighbourMinHeight"/> on a short card) above the status line.
        /// </summary>
        void PlaceDoneBody(bool done)
        {
            if (!_built || _layout.PointPixels <= 0f)
                return;
            var cards = done && _neighbourCards[0] != null && _neighbourCards[0].gameObject.activeSelf;
            var pad = MapHeadquartersLayout.Pad;
            var gap = MapHeadquartersLayout.Gap;
            var region = _layout.StatusTop - _layout.BodyTop;
            var cardHeight = 0f;
            if (cards)
            {
                var room = region - MapHeadquartersLayout.BodyHeight - gap * 2f;
                cardHeight = Mathf.Clamp((room - gap) * 0.5f, NeighbourMinHeight, UiMetrics.CardHeight);
            }

            var cardsHeight = cards ? cardHeight * 2f + gap * 2f : 0f;
            var height = done ? Mathf.Max(MapHeadquartersLayout.BodyHeight, region - cardsHeight) : MapHeadquartersLayout.BodyHeight;
            Top(_body.rectTransform, pad, _layout.BodyTop, height);
            _body.fontSize = done ? UiType.Body.FontSize(_unit) : UiType.Label.FontSize(_unit);
            if (!cards)
                return;

            var top = _layout.BodyTop + height + gap;
            for (var i = 0; i < 2; i++)
            {
                Top(_neighbourCards[i], pad, top + i * (cardHeight + gap), cardHeight);
                PlaceNeighbour(i, cardHeight);
            }
        }

        void PlaceNeighbour(int index, float cardHeight)
        {
            var u = _unit;
            UiGlass.Refit(_neighbourCards[index], UiMetrics.RadiusCard, 0f, 0f, u);
            var inset = MapHeadquartersLayout.Pad;
            var icon = (RectTransform)_neighbourIcons[index].transform;
            icon.anchorMin = new Vector2(0f, 0.5f);
            icon.anchorMax = new Vector2(0f, 0.5f);
            icon.pivot = new Vector2(0f, 0.5f);
            icon.sizeDelta = new Vector2(NeighbourIcon * u, NeighbourIcon * u);
            icon.anchoredPosition = new Vector2(inset * u, 0f);
            var left = inset * 2f + NeighbourIcon;
            var name = _neighbourNames[index];
            var bonus = _neighbourBonus[index];
            var withBonus = bonus.gameObject.activeSelf;
            var nameLine = LineOf(UiType.CardTitleStrong);
            var bonusLine = LineOf(UiType.Label);
            var lines = withBonus ? nameLine + bonusLine : nameLine;
            var top = Mathf.Max(0f, (cardHeight - lines) * 0.5f);
            Line(name.rectTransform, left, inset, top, nameLine);
            FitWidth(name, UiType.CardTitleStrong.FontSize(u), u);
            if (!withBonus)
                return;
            Line(bonus.rectTransform, left, inset, top + nameLine, bonusLine);
            FitWidth(bonus, UiType.Label.FontSize(u), u);
        }

        /// <summary>
        /// A style's line box in points: its type-scale line, never under the font's own line plus a point for the
        /// rounding of the size to whole canvas units (name 19, bonus 16: both fit the 36 pt card).
        /// </summary>
        static float LineOf(UiTextStyle style) => Mathf.Max(style.Line, Mathf.Ceil(style.Size * FontLine) + 1f);

        /// <summary>The style's size, smaller only as far as the line needs to fit its box's width, never under 12 pt.</summary>
        internal static void FitWidth(Text text, int size, float u)
        {
            var floor = Mathf.Min(size, Mathf.Max(1, Mathf.RoundToInt(UiType.MinPoints * u)));
            var width = text.rectTransform.rect.width;
            text.fontSize = size;
            while (text.fontSize > floor && width > 0f && text.preferredWidth > width)
                text.fontSize--;
        }

        /// <summary>A line <paramref name="top"/> points under a card's top, inset left and right, in points.</summary>
        void Line(RectTransform rect, float left, float right, float top, float height)
        {
            var u = _unit;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(left * u, -(top + height) * u);
            rect.offsetMax = new Vector2(-right * u, -top * u);
        }

        void FitConfirm(float screenWidth, float screenHeight, float scale, float u)
        {
            OverlayWidgets.Stretch(_confirm);
            var width = Mathf.Min(420f * u, screenWidth / scale * 0.8f);
            _confirmFreeShown = _previewFirst.Length > 0;
            var free = _confirmFreeShown ? FreeHeight : 0f;
            var height = MapHeadquartersLayout.Pad * 2f + MapHeadquartersLayout.TitleHeight + 52f + free + UiMetrics.ActionHeight + MapHeadquartersLayout.Gap;
            _confirmCard.anchorMin = new Vector2(0.5f, 0.5f);
            _confirmCard.anchorMax = new Vector2(0.5f, 0.5f);
            _confirmCard.pivot = new Vector2(0.5f, 0.5f);
            _confirmCard.sizeDelta = new Vector2(width, height * u);
            _confirmCard.anchoredPosition = Vector2.zero;
            UiGlass.Refit(_confirmCard, UiMetrics.RadiusPanel, UiShapes.PanelShadowOffset, UiShapes.PanelShadowBlur, u);
            var pad = MapHeadquartersLayout.Pad;
            Top(_confirmTitle.rectTransform, pad, pad, MapHeadquartersLayout.TitleHeight);
            _confirmTitle.fontSize = UiType.PanelTitle.FontSize(u);
            Top(_confirmBody.rectTransform, pad, pad + MapHeadquartersLayout.TitleHeight, 52f);
            _confirmBody.fontSize = UiType.Body.FontSize(u);
            Top(_confirmFree.rectTransform, pad, pad + MapHeadquartersLayout.TitleHeight + 52f, FreeHeight);
            _confirmFree.fontSize = UiType.Label.FontSize(u);
            var buttonsTop = pad + MapHeadquartersLayout.TitleHeight + 52f + free + MapHeadquartersLayout.Gap;
            var half = (width / u - pad * 3f) * 0.5f;
            _confirmNo = UiButtons.AtUnit(_confirmNo, u);
            _confirmYes = UiButtons.AtUnit(_confirmYes, u);
            Slot((RectTransform)_confirmNo.transform, pad, buttonsTop, half, UiMetrics.ActionHeight);
            Slot((RectTransform)_confirmYes.transform, pad * 2f + half, buttonsTop, half, UiMetrics.ActionHeight);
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
            _rowFills = new Image[cities.Length];
            _rowNames = new Text[cities.Length];
            _rowPlates = new Text[cities.Length];
            _rowTypical = new Text[cities.Length];
            _rowLines = new Image[cities.Length];
            for (var i = 0; i < cities.Length; i++)
            {
                var row = UiGlass.Card(_content, RowPrefix + cities[i].Id, u, out var rowFill);
                rowFill.raycastTarget = true;
                _rows[i] = row;
                _rowGroups[i] = row.gameObject.AddComponent<CanvasGroup>();
                _rowFills[i] = rowFill;
                var line = row.Find("Line");
                _rowLines[i] = line != null ? line.GetComponent<Image>() : null;
                var button = row.gameObject.AddComponent<Button>();
                button.targetGraphic = rowFill;
                var id = cities[i].Id;
                button.onClick.AddListener(() => Select(id));
                var badge = UiGlass.Badge(row, "Plate", u, out _);
                _rowPlates[i] = UiGlass.Label(badge, "Text", UiType.BadgeStrong, u);
                _rowPlates[i].alignment = TextAnchor.MiddleCenter;
                OverlayWidgets.Stretch(_rowPlates[i].rectTransform);
                _rowNames[i] = UiGlass.Label(row, "Name", UiType.CardTitleStrong, u);
                _rowNames[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                _rowNames[i].verticalOverflow = VerticalWrapMode.Truncate;
                var typical = UiGlass.Label(row, "TypicalCargo", UiType.Label, u);
                typical.color = MapHudPalette.InkSecondary;
                typical.alignment = TextAnchor.MiddleRight;
                typical.horizontalOverflow = HorizontalWrapMode.Overflow;
                typical.verticalOverflow = VerticalWrapMode.Overflow;
                typical.gameObject.SetActive(false);
                _rowTypical[i] = typical;
            }

            _empty = UiGlass.Label(_card, "Empty", UiType.Secondary, u);
            for (var i = 0; i < 2; i++)
            {
                var neighbour = UiGlass.Card(_card, NeighbourPrefix + i, u, out var neighbourFill);
                neighbourFill.raycastTarget = false;
                _neighbourCards[i] = neighbour;
                _neighbourIcons[i] = UiGlass.Icon(neighbour, "Icon", UiIcons.City, NeighbourIcon, MapHudPalette.Cyan, u);
                _neighbourNames[i] = UiGlass.Label(neighbour, "Name", UiType.CardTitleStrong, u);
                _neighbourBonus[i] = UiGlass.Label(neighbour, "Bonus", UiType.Label, u);
                _neighbourBonus[i].color = MapHudPalette.Amber;
                foreach (var text in new[] { _neighbourNames[i], _neighbourBonus[i] })
                {
                    // One line each, sized by PlaceNeighbour to the card's width; never cut by its box.
                    text.alignment = TextAnchor.MiddleLeft;
                    text.horizontalOverflow = HorizontalWrapMode.Overflow;
                    text.verticalOverflow = VerticalWrapMode.Overflow;
                    text.resizeTextForBestFit = false;
                }

                neighbour.gameObject.SetActive(false);
            }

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
            _confirmTitle = UiGlass.Label(_confirmCard, "Title", UiType.PanelTitle, u);
            _confirmBody = UiGlass.Label(_confirmCard, "Body", UiType.Body, u);
            _confirmBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            _confirmBody.verticalOverflow = VerticalWrapMode.Truncate;
            _confirmBody.alignment = TextAnchor.UpperLeft;
            _confirmFree = UiGlass.Label(_confirmCard, "Free", UiType.Label, u);
            _confirmFree.color = MapHudPalette.Cyan;
            _confirmFree.alignment = TextAnchor.MiddleLeft;
            _confirmFree.gameObject.SetActive(false);
            _confirmNo = UiButtons.Secondary(_confirmCard, ConfirmNoName, u);
            _confirmNo.onClick.AddListener(Back);
            _confirmYes = UiButtons.Primary(_confirmCard, ConfirmYesName, u);
            _confirmYes.onClick.AddListener(Confirm);
            _confirm.gameObject.SetActive(false);

            UiPanelFade.Attach(gameObject);
            _order = MapHeadquartersList.Order(LocaleService.CurrentCode);
            ApplyFilter();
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
