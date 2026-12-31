using System;
using System.Collections.Generic;
using LogistiCore.Facility;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// The 81 province markers (İ2). At world scale they collapse into count badges.
    /// <para>
    /// Visual identity step 6: a city is a small dot that says something (<see cref="MapCityMarks"/>: quiet, open
    /// jobs, the player's warehouse, read from the stores the map already holds), its name has no plate (Barlow,
    /// a thin dark edge; big cities white and SemiBold, small ones smaller and dimmer), and the selected city
    /// wears two thin rings, the outer one spreading out once when it is tapped. Sizes are design points.
    /// </para>
    /// Labels stay a constant screen size and hide at world framing; inside the country, names follow the zoom
    /// by population tier (<see cref="MapCityLabelLod"/>): tiers 1–2 and the facility city at the Türkiye framing,
    /// smaller cities as you zoom in, never two plates on top of each other.
    /// Positions update while the camera moves. They do not rebuild geometry.
    /// <para>
    /// A scene made before İ2 holds eight markers with the old ids: in play mode the layer renames them to their
    /// İ2 ids and adds the missing cities once, as copies of the first marker and plate, so the scene file does not
    /// have to change. A scene made by today's setup already holds all 81.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapMarkerLayer : MonoBehaviour
    {
        [SerializeField] Camera mapCamera;
        [SerializeField] RectTransform labelRoot;
        [SerializeField] MapCityMarker[] markers;
        [SerializeField] Text[] labels;

        readonly List<Binding> _bindings = new List<Binding>(81);
        readonly List<GroupMark> _groups = new List<GroupMark>(4);
        string _selectedId;
        Vector3 _lastCameraPosition;
        float _lastSize = -1f;
        int _lastWidth;
        int _lastHeight;
        bool _subscribed;
        bool _fading;
        bool _namesChanged;
        MarkerView[] _views;
        Vector2[] _world;
        Vector2[] _screen;
        int[] _cluster;
        bool[] _together;
        bool[] _individual;
        float[] _shown;
        Canvas _canvas;
        Sprite _iconSprite;

        /// <summary>
        /// Test seam: the safe area the labels keep inside instead of <see cref="Screen.safeArea"/>, which in Edit mode
        /// belongs to whichever Editor view drew last. Null (the default, always in the player) reads the screen.
        /// </summary>
        internal Rect? PosedSafeArea { get; set; }

        Vector2[] _labelCenter;
        Vector2[] _labelHalf;
        bool[] _labelOpen;
        int[] _fittedFont;
        float[] _fittedWidth;
        string[] _fittedText;
        Image[] _plates;
        Outline[] _nameEdges;
        float[] _reach;
        int[] _labelSide;
        MapCityMark[] _mark;
        // Akış 7: the cities the headquarters screen previews (the backend's two free neighbours), "" for none.
        string _previewFirst = "";
        string _previewSecond = "";
        int _previewA = -1;
        int _previewB = -1;
        bool _previewChanged;
        bool _marksDirty = true;
        float _marksPoll;
        float _point = 1f;
        int _selectedIndex = -1;
        SpriteRenderer _ringInner;
        SpriteRenderer _ringOuter;
        float _spreadElapsed = MapCityMarks.SpreadSeconds;
        bool _spreading;
        FacilityEffectsSettings _effects;

        /// <summary>The stores are read again this often (editor fixtures and the demo raise no event), as the route layer does.</summary>
        internal const float MarksPollSeconds = 2f;

        /// <summary>The selected city's name (it comes forward); the other names are <see cref="UiType.MapCity"/> and <see cref="UiType.MapCityStrong"/>.</summary>
        internal static readonly UiTextStyle SelectedName = new UiTextStyle(15f, 18f, true, Color.white);

        /// <summary>Cities of this tier or bigger write their names white and SemiBold; smaller ones smaller and dim.</summary>
        internal const int BigCityTier = 1;

        // Quieter than a big city's white, still plainly readable on the map's mid tones.
        internal static readonly Color SmallNameColor = new Color(0.80f, 0.86f, 0.91f, 1f);
        internal static readonly Color NameEdgeColor = new Color(0.016f, 0.043f, 0.075f, 0.92f);

        /// <summary>The dark edge around a name, and the room kept at each end of it, in design points.</summary>
        internal const float NameEdgePoints = 0.9f;
        internal const float NamePadPoints = 2f;
        MapCommandShell _shell;
        bool _shellSearched;
        int _shellSearchFrame;
        bool _placedContextOpen;
        float _placedNamesEdge = float.PositiveInfinity;
        const int ShellSearchFrames = 20;
        // Map controls the city names keep clear of: the transport button and its open list (fb8 6), and the
        // floating tab bar, the status chip and the road event icons (visual identity step 6: a name without a
        // plate must not sit under any of them).
        readonly Rect[] _obstacles = new Rect[6 + MapPanelCover.Max + MapRoadMomentBubble.Max + MapRoadEventLayer.MaxIcons];
        readonly Rect[] _placedObstacles = new Rect[6 + MapPanelCover.Max + MapRoadMomentBubble.Max + MapRoadEventLayer.MaxIcons];
        int _obstacleCount;
        int _placedObstacleCount = -1;
        // Owner, 21 Dec: the HUD a name may never sit under (the top chips' band and the floating tab bar); a name
        // there hides and its dot stays (MapCityLabelLod.HideUnderChrome).
        readonly Rect[] _chrome = new Rect[2 + MapPanelCover.Max];
        Rect _tabBarRect;
        bool _hasTabBar;
        bool[] _eligible;
        int[] _order;
        int[] _tier;
        int _maxTier = 2;
        string _facilityCityId;
        bool _orderReady;
        int _storeVersion;

        public string SelectedId => _selectedId;
        public int MarkerCount => markers == null ? 0 : markers.Length;

        /// <summary>What a city's dot says, as last read from the stores (tests read it).</summary>
        internal MapCityMark MarkOf(string cityId)
        {
            if (markers == null || _mark == null)
                return MapCityMark.Quiet;
            for (var i = 0; i < markers.Length && i < _mark.Length; i++)
            {
                if (markers[i] != null && markers[i].CityId == cityId)
                    return _mark[i];
            }

            return MapCityMark.Quiet;
        }

        /// <summary>The marker index of a city, or -1 (tests read its dot and halo with it).</summary>
        internal int IndexOfCity(string cityId)
        {
            for (var i = 0; markers != null && i < markers.Length; i++)
            {
                if (markers[i] != null && markers[i].CityId == cityId)
                    return i;
            }

            return -1;
        }

        /// <summary>
        /// Akış 7: lights <paramref name="first"/> and <paramref name="second"/> (ids the backend's read named) as
        /// the headquarters preview; empty ids clear it. Nothing about them is computed here.
        /// </summary>
        public void SetPreview(string first, string second)
        {
            first = first ?? "";
            second = second ?? "";
            if (first == _previewFirst && second == _previewSecond)
                return;
            _previewFirst = first;
            _previewSecond = second;
            _previewA = first.Length > 0 ? MapCities.IndexOf(first) : -1;
            _previewB = second.Length > 0 ? MapCities.IndexOf(second) : -1;
            _previewChanged = true;
        }

        public void ClearPreview()
        {
            SetPreview("", "");
        }

        /// <summary>True when the city of marker <paramref name="index"/> is previewed.</summary>
        internal bool Previewed(int index)
        {
            if ((_previewA < 0 && _previewB < 0) || markers == null || index < 0 || index >= markers.Length || markers[index] == null)
                return false;
            var id = markers[index].CityId;
            if (string.IsNullOrEmpty(id))
                return false;
            var city = MapCities.IndexOf(id);
            return city >= 0 && (city == _previewA || city == _previewB);
        }

        internal SpriteRenderer InnerRing => _ringInner;
        internal SpriteRenderer OuterRing => _ringOuter;
        internal bool Spreading => _spreading;

        internal SpriteRenderer DotOf(int index)
        {
            return _views != null && index >= 0 && index < _views.Length ? _views[index].Core : null;
        }

        internal SpriteRenderer HaloOf(int index)
        {
            return _views != null && index >= 0 && index < _views.Length ? _views[index].Glow : null;
        }

        /// <summary>Tests pick the effects quality (Low: the outer ring is in place at once).</summary>
        internal FacilityEffectsSettings EffectsSettings
        {
            get => _effects;
            set => _effects = value;
        }

        /// <summary>Starts the outer ring's spread again (a tap does; tests step it with <see cref="StepSpread"/>).</summary>
        internal void BeginSpread()
        {
            var still = UiFeel.Transition(UiFeel.Read(ref _effects)) <= 0f;
            _spreadElapsed = still ? MapCityMarks.SpreadSeconds : 0f;
            _spreading = !still && _selectedId != null;
        }

        /// <summary>Moves the outer ring's spread on by <paramref name="seconds"/>. No allocation.</summary>
        internal void StepSpread(float seconds)
        {
            if (!_spreading)
                return;
            _spreadElapsed += Mathf.Max(0f, seconds);
            if (_spreadElapsed >= MapCityMarks.SpreadSeconds)
            {
                _spreadElapsed = MapCityMarks.SpreadSeconds;
                _spreading = false;
            }

            PlaceRings(_lastSize, _lastHeight);
        }

        internal int IndividualCount
        {
            get
            {
                var count = 0;
                if (_individual == null)
                    return 0;
                for (var i = 0; i < _individual.Length; i++)
                {
                    if (_individual[i])
                        count++;
                }

                return count;
            }
        }

        internal int ActiveAggregateCount
        {
            get
            {
                var count = 0;
                for (var i = 0; i < _groups.Count; i++)
                {
                    if (_groups[i].Active)
                        count++;
                }

                return count;
            }
        }

        internal int LargestAggregateMembers
        {
            get
            {
                var largest = 0;
                for (var i = 0; i < _groups.Count; i++)
                {
                    if (_groups[i].Active && _groups[i].Members > largest)
                        largest = _groups[i].Members;
                }

                return largest;
            }
        }

        internal bool TryAggregateHitPoint(out Vector2 screen, out int members)
        {
            for (var i = 0; i < _groups.Count; i++)
            {
                if (!_groups[i].Active)
                    continue;

                screen = _groups[i].Screen;
                members = _groups[i].Members;
                return true;
            }

            screen = default;
            members = 0;
            return false;
        }

        internal bool TryMarkerScreen(int index, out Vector2 screen)
        {
            if (_screen == null || index < 0 || index >= _screen.Length)
            {
                screen = default;
                return false;
            }

            screen = _screen[index];
            return true;
        }

        public event Action SelectionChanged;

        void OnEnable()
        {
            if (!Application.isPlaying)
                return;

            if (mapCamera == null)
                mapCamera = Camera.main;

            CompleteCities();
            Subscribe();
            ApplyViewport(Screen.width, Screen.height, snap: true);
        }

        void OnDisable()
        {
            Unsubscribe();
        }

        void OnDestroy()
        {
            for (var i = 0; i < _groups.Count; i++)
                _groups[i].DestroyMark();
            _groups.Clear();
            DestroyRing(_ringInner);
            DestroyRing(_ringOuter);
        }

        static void DestroyRing(SpriteRenderer ring)
        {
            if (ring == null)
                return;
            if (Application.isPlaying)
                Destroy(ring.gameObject);
            else
                DestroyImmediate(ring.gameObject);
        }

        void LateUpdate()
        {
            _marksPoll += Time.unscaledDeltaTime;
            if (_marksPoll >= MarksPollSeconds)
            {
                _marksPoll = 0f;
                _marksDirty = true;
            }

            ApplyViewport(Screen.width, Screen.height, snap: false);
            if (_spreading)
                StepSpread(Time.unscaledDeltaTime);
        }

        void OnStoresChanged()
        {
            _marksDirty = true;
        }

        /// <summary>
        /// Gives every catalog city a marker and a label: old-id markers take their İ2 id, missing cities get a
        /// copy of the first marker (and its plate) at their position. Runs once, when the layer is first enabled.
        /// </summary>
        internal void CompleteCities()
        {
            if (markers == null || markers.Length == 0 || markers[0] == null)
                return;

            var cities = MapCities.All;
            var byCity = new MapCityMarker[cities.Length];
            var labelByCity = new Text[cities.Length];
            for (var i = 0; i < markers.Length; i++)
            {
                var marker = markers[i];
                var index = marker != null ? MapCities.IndexOf(marker.CityId) : -1;
                if (index < 0 || byCity[index] != null)
                    continue;
                if (marker.CityId != cities[index].Id)
                    marker.Assign(cities[index].Id);
                var at = MapProjection.Project(cities[index].Latitude, cities[index].Longitude);
                marker.transform.position = new Vector3(at.x, at.y, marker.transform.position.z);
                byCity[index] = marker;
                labelByCity[index] = labels != null && i < labels.Length ? labels[i] : null;
            }

            var complete = markers.Length == cities.Length;
            for (var i = 0; complete && i < cities.Length; i++)
                complete = byCity[i] != null && markers[i] == byCity[i];
            if (complete)
                return;

            var template = markers[0];
            var templateLabel = labels != null && labels.Length > 0 ? labels[0] : null;
            var templatePlate = templateLabel != null ? templateLabel.transform.parent : null;
            if (templatePlate == labelRoot)
                templatePlate = null;
            for (var i = 0; i < cities.Length; i++)
            {
                if (byCity[i] != null)
                    continue;
                var city = cities[i];
                var world = MapProjection.Project(city.Latitude, city.Longitude);
                var copy = Instantiate(template, template.transform.parent);
                copy.name = "City_" + city.Id;
                copy.transform.position = new Vector3(world.x, world.y, template.transform.position.z);
                copy.Assign(city.Id);
                byCity[i] = copy;
                if (templatePlate != null)
                {
                    var plate = Instantiate(templatePlate.gameObject, templatePlate.parent);
                    plate.name = "Plate_" + city.Id;
                    plate.SetActive(false);
                    labelByCity[i] = plate.GetComponentInChildren<Text>(true);
                    if (labelByCity[i] != null)
                    {
                        labelByCity[i].name = "Label_" + city.Id;
                        labelByCity[i].text = string.Empty;
                    }
                }
                else if (templateLabel != null)
                {
                    labelByCity[i] = Instantiate(templateLabel, templateLabel.transform.parent);
                    labelByCity[i].name = "Label_" + city.Id;
                    labelByCity[i].text = string.Empty;
                    labelByCity[i].gameObject.SetActive(false);
                }
            }

            markers = byCity;
            labels = labelByCity;
            _views = null;
            _labelOpen = null;
            _orderReady = false;
        }

        public bool TrySelect(Vector2 screen, out string cityId)
        {
            cityId = null;
            if (markers == null || mapCamera == null)
                return false;

            EnsureCapacity();
            if (_screen == null)
                ApplyViewport(Screen.width < 1 ? 1 : Screen.width, Screen.height < 1 ? 1 : Screen.height, snap: true);

            var bestGroup = -1;
            var bestGroupDistance = MapMarkerLod.AggregateHitRadius * MapMarkerLod.AggregateHitRadius;
            for (var i = 0; i < _groups.Count; i++)
            {
                var group = _groups[i];
                if (!group.Active)
                    continue;

                var delta = group.Screen - screen;
                var distance = delta.sqrMagnitude;
                if (distance <= bestGroupDistance)
                {
                    bestGroupDistance = distance;
                    bestGroup = i;
                }
            }

            if (bestGroup >= 0)
            {
                var rig = mapCamera.GetComponent<MapCameraRig>();
                if (rig != null)
                    rig.FocusTurkey();
                return true;
            }

            // The touch target is 24 pt around the dot whatever the dot's size; the nearest city wins.
            var hit = MapCityMarks.HitRadiusPixels(_lastHeight > 0 ? _lastHeight : Screen.height);
            var best = hit * hit;
            MapCityMarker chosen = null;
            for (var i = 0; i < markers.Length; i++)
            {
                var marker = markers[i];
                if (marker == null || _individual == null || i >= _individual.Length || !_individual[i])
                    continue;

                var point = _screen[i];
                var dx = point.x - screen.x;
                var dy = point.y - screen.y;
                var distance = dx * dx + dy * dy;
                if (distance < best)
                {
                    best = distance;
                    chosen = marker;
                }
            }

            if (chosen == null)
                return false;

            SetSelected(chosen.CityId);
            cityId = chosen.CityId;
            return true;
        }

        public void ClearSelection()
        {
            if (_selectedId == null)
                return;

            SetSelected(null);
        }

        /// <summary>Selects <paramref name="cityId"/> as a tap on it does (a list's choice: the ring follows it).</summary>
        public void Select(string cityId)
        {
            if (string.IsNullOrEmpty(cityId) || cityId == _selectedId || !MapCities.TryGet(cityId, out _))
                return;

            EnsureCapacity();
            SetSelected(cityId);
        }

        /// <summary>
        /// While the headquarters is chosen every city is open to choose, so none carries a lock, and none is the
        /// headquarters yet: Ankara glowed as if it had been chosen (31 Dec). Set by
        /// <see cref="MapHeadquartersPanel"/>; the marks are drawn again when it changes.
        /// </summary>
        public bool HidesLocks
        {
            get => _hidesLocks;
            set
            {
                if (_hidesLocks == value)
                    return;
                _hidesLocks = value;
                _marksDirty = true;
            }
        }

        bool _hidesLocks;

        public bool TryGetLocalizedName(string cityId, out string name)
        {
            name = null;
            for (var i = 0; i < _bindings.Count; i++)
            {
                if (_bindings[i].CityId == cityId)
                {
                    name = _bindings[i].Value;
                    return !string.IsNullOrEmpty(name);
                }
            }

            return false;
        }

        internal void ApplyViewport(int width, int height, bool snap)
        {
            if (mapCamera == null || markers == null)
                return;

            EnsureCapacity();
            var position = mapCamera.transform.position;
            var size = mapCamera.orthographicSize;
            CollectObstacles(width, height);
            if (snap)
                _marksDirty = true;
            var marksChanged = false;
            if (_marksDirty)
            {
                _marksDirty = false;
                marksChanged = ReadMarks();
            }

            var previewChanged = _previewChanged;
            _previewChanged = false;
            if (!snap && !_fading && !_namesChanged && !marksChanged && !previewChanged &&
                position == _lastCameraPosition &&
                Mathf.Approximately(size, _lastSize) &&
                width == _lastWidth &&
                height == _lastHeight &&
                !ObstaclesMoved() &&
                ContextOpen() == _placedContextOpen &&
                NamesEdge().Equals(_placedNamesEdge))
            {
                return;
            }

            // The names keep out of the right-hand panel: place them again when it opens or closes, even when the
            // camera stays where it was.
            _placedContextOpen = ContextOpen();
            _placedNamesEdge = NamesEdge();
            _placedObstacleCount = _obstacleCount;
            for (var i = 0; i < _obstacleCount; i++)
                _placedObstacles[i] = _obstacles[i];

            _namesChanged = false;
            _lastCameraPosition = position;
            _lastSize = size;
            _lastWidth = width;
            _lastHeight = height;

            var count = markers.Length;
            var center = new Vector2(position.x, position.y);
            var units = MapMarkerLod.UnitsPerPixel(size, height);
            _point = UiScale.Screen(height);
            _selectedIndex = -1;
            for (var i = 0; i < count; i++)
            {
                var marker = markers[i];
                if (marker != null && _selectedId != null && marker.CityId == _selectedId)
                    _selectedIndex = i;
                if (marker == null)
                {
                    _world[i] = center;
                    _screen[i] = new Vector2(width * 0.5f, height * 0.5f);
                    continue;
                }

                var world = marker.transform.position;
                _world[i] = new Vector2(world.x, world.y);
                _screen[i] = MapMarkerLod.ToScreen(_world[i], center, units, width, height);
            }

            var aspect = mapCamera.aspect < 0.05f ? (height < 1 ? 1f : width / (float)height) : mapCamera.aspect;
            MapFrames.Turkey(out var turkeyMin, out var turkeyMax);
            MapViewMath.Fit(turkeyMin, turkeyMax, aspect, MapFrames.TurkeyFocusPadding, out _, out var turkeyFrame);
            MapMarkerLod.Cluster(_screen, count, MapMarkerLod.AtCountryScale(size, turkeyFrame), _together, _cluster);

            var groupSlot = 0;
            for (var i = 0; i < count; i++)
            {
                var members = MapMarkerLod.ClusterSize(_cluster, count, i);
                _individual[i] = members < 2;
                if (!_individual[i] && _cluster[i] == i)
                {
                    var group = RentGroup(groupSlot);
                    groupSlot++;
                    group.Active = true;
                    group.Members = members;
                    var worldCentroid = MapMarkerLod.Centroid(_world, _cluster, count, i);
                    group.Screen = MapMarkerLod.ToScreen(worldCentroid, center, units, width, height);
                    PlaceGroup(group, worldCentroid, size, height);
                }
            }

            for (var i = groupSlot; i < _groups.Count; i++)
            {
                _groups[i].Active = false;
                _groups[i].Members = 0;
            }

            var step = snap ? 1f : Mathf.Min(0.05f, Time.unscaledDeltaTime) * 6f;
            _fading = false;
            for (var i = 0; i < count; i++)
            {
                var target = _individual[i] ? 1f : 0f;
                _shown[i] = snap ? target : Mathf.MoveTowards(_shown[i], target, step);
                if (Mathf.Abs(_shown[i] - target) > 0.01f)
                    _fading = true;
                PlaceMarker(i, size, height);
            }

            for (var i = 0; i < _groups.Count; i++)
            {
                var group = _groups[i];
                var target = group.Active ? 1f : 0f;
                group.Shown = snap ? target : Mathf.MoveTowards(group.Shown, target, step);
                if (Mathf.Abs(group.Shown - target) > 0.01f)
                    _fading = true;
                ApplyGroupFade(group);
            }

            PlaceRings(size, height);
            PlaceLabels(count, width, height, size <= turkeyFrame * 1.35f, size, turkeyFrame);
        }

        void SetSelected(string cityId)
        {
            var changed = _selectedId != cityId;
            _selectedId = cityId;
            if (cityId == null)
                _spreading = false;
            else if (changed && Application.isPlaying)
                BeginSpread();
            else if (changed)
                _spreadElapsed = MapCityMarks.SpreadSeconds;
            SelectionChanged?.Invoke();
            _lastSize = -1f;
            ApplyViewport(_lastWidth < 1 ? Screen.width : _lastWidth, _lastHeight < 1 ? Screen.height : _lastHeight, snap: true);
        }

        void Subscribe()
        {
            if (_subscribed || markers == null)
                return;

            for (var i = 0; i < markers.Length; i++)
            {
                var marker = markers[i];
                var label = labels != null && i < labels.Length ? labels[i] : null;
                if (marker == null)
                    continue;

                var binding = new Binding
                {
                    CityId = marker.CityId,
                    Source = new LocalizedString(MapContent.Table, MapContent.CityKey(marker.CityId))
                };
                var index = i;
                binding.Handler = value =>
                {
                    binding.Value = value ?? string.Empty;
                    ReceiveCityName(index, binding.Value);
                };
                binding.Source.StringChanged += binding.Handler;
                _bindings.Add(binding);
            }

            MapJobsContractsRead.Applied -= OnStoresChanged;
            MapJobsContractsRead.Applied += OnStoresChanged;
            MapFacilityWarehouseRead.Applied -= OnStoresChanged;
            MapFacilityWarehouseRead.Applied += OnStoresChanged;
            MapDispatchDemo.Changed -= OnStoresChanged;
            MapDispatchDemo.Changed += OnStoresChanged;
            MapCityStore.Changed -= OnStoresChanged;
            MapCityStore.Changed += OnStoresChanged;
            _marksDirty = true;
            _subscribed = true;
        }

        /// <summary>
        /// Writes a city's localized name on its label. Localization answers after the first layout (and again on a
        /// language change), so this is where a name reaches a plate that was already fitted: the next frame fits the
        /// plates and places the labels again, even though the camera has not moved.
        /// </summary>
        internal void ReceiveCityName(int index, string value)
        {
            var label = labels != null && index >= 0 && index < labels.Length ? labels[index] : null;
            if (label == null)
                return;

            var text = value ?? string.Empty;
            if (label.text == text)
                return;

            label.text = text;
            _namesChanged = true;
        }

        void Unsubscribe()
        {
            if (!_subscribed)
                return;

            MapJobsContractsRead.Applied -= OnStoresChanged;
            MapFacilityWarehouseRead.Applied -= OnStoresChanged;
            MapDispatchDemo.Changed -= OnStoresChanged;
            MapCityStore.Changed -= OnStoresChanged;
            for (var i = 0; i < _bindings.Count; i++)
                _bindings[i].Source.StringChanged -= _bindings[i].Handler;

            _bindings.Clear();
            _subscribed = false;
        }

        void EnsureCapacity()
        {
            var count = markers.Length;
            if (_views != null && _views.Length == count)
                return;

            _views = new MarkerView[count];
            _world = new Vector2[count];
            _screen = new Vector2[count];
            _cluster = new int[count];
            _together = new bool[count * count];
            _individual = new bool[count];
            _shown = new float[count];
            _mark = new MapCityMark[count];
            _marksDirty = true;
            for (var i = 0; i < count; i++)
            {
                var marker = markers[i];
                var view = new MarkerView { Marker = marker };
                if (marker != null)
                {
                    var renderers = marker.GetComponentsInChildren<SpriteRenderer>(true);
                    for (var r = 0; r < renderers.Length; r++)
                    {
                        var renderer = renderers[r];
                        if (renderer.gameObject.name == "Glow")
                            view.Glow = renderer;
                        else if (renderer.gameObject.name == "Core")
                            view.Core = renderer;
                    }

                    if (_iconSprite == null && view.Core != null)
                        _iconSprite = view.Core.sprite;
                    view.Lock = LockOf(marker);
                }

                _views[i] = view;
                _individual[i] = true;
                _shown[i] = 1f;
            }
        }

        void PlaceMarker(int index, float orthographicSize, float screenHeight)
        {
            var view = _views[index];
            if (view.Marker == null)
                return;

            // The dot is its mark's size in design points at every zoom; the selected city's is a little larger.
            var mark = _mark != null && index < _mark.Length ? _mark[index] : MapCityMark.Quiet;
            var selected = index == _selectedIndex;
            var preview = Previewed(index);
            var points = preview ? Mathf.Max(MapCityMarks.Points(mark), MapCityMarks.PreviewPoints) : MapCityMarks.Points(mark);
            var pixels = points * _point * (selected ? MapCityMarks.SelectedDotScale : 1f);
            var scale = MapMarkerLod.ScaleForPixels(pixels, orthographicSize, screenHeight);
            view.Marker.transform.localScale = new Vector3(scale, scale, 1f);

            var shown = _shown[index];
            var visible = shown > 0.01f;
            if (view.Core != null)
            {
                var sprite = mark == MapCityMark.Warehouse ? MapCityMarks.Diamond() : MapCityMarks.Disc();
                if (view.Core.sprite != sprite)
                    view.Core.sprite = sprite;
                if (view.Core.enabled != visible)
                    view.Core.enabled = visible;
                if (visible)
                {
                    var color = MapCityMarks.ColorOf(mark);
                    // A quiet city that is selected lights up like one with jobs: it is the one being looked at.
                    if (selected && mark == MapCityMark.Quiet)
                        color = MapCityMarks.Jobs;
                    if (preview && mark != MapCityMark.Warehouse)
                        color = MapCityMarks.Preview;
                    color.a *= shown;
                    view.Core.color = color;
                }
            }

            if (view.Lock != null)
            {
                var locked = visible && mark == MapCityMark.Locked && view.Lock.sprite != null;
                if (view.Lock.enabled != locked)
                    view.Lock.enabled = locked;
                if (locked)
                {
                    // The dot's sprite spans its points; the lock spans LockPoints, over it (akış 8).
                    var dotUnits = view.Core != null && view.Core.sprite != null ? view.Core.sprite.bounds.size.x * view.Core.transform.localScale.x : 1f;
                    var lockUnits = Mathf.Max(0.0001f, view.Lock.sprite.bounds.size.x);
                    var s = MapCityMarks.LockPoints / points * dotUnits / lockUnits;
                    view.Lock.transform.localScale = new Vector3(s, s, 1f);
                    var ink = MapCityMarks.LockInk;
                    ink.a *= shown;
                    view.Lock.color = ink;
                }
            }

            if (view.Glow != null)
            {
                // Only the warehouse city has a halo; the other dots are plain.
                // Akış 7: and a previewed city (the headquarters screen's free neighbours), in cyan.
                var halo = visible && (mark == MapCityMark.Warehouse || preview);
                if (view.Glow.enabled != halo)
                    view.Glow.enabled = halo;
                if (halo)
                {
                    var sprite = MapCityMarks.Halo();
                    if (view.Glow.sprite != sprite)
                        view.Glow.sprite = sprite;
                    var haloScale = MapCityMarks.HaloPoints / points / (selected ? MapCityMarks.SelectedDotScale : 1f);
                    view.Glow.transform.localScale = new Vector3(haloScale, haloScale, 1f);
                    var color = mark == MapCityMark.Warehouse ? MapCityMarks.HaloColor : MapCityMarks.PreviewHaloColor;
                    color.a *= shown;
                    view.Glow.color = color;
                }
            }
        }

        /// <summary>
        /// Reads what every dot says from the stores the map already holds: the player's warehouse city from the
        /// warehouse read, the cities open jobs leave from the jobs list. Nothing is derived beyond "is there one".
        /// A read that has not arrived leaves its cities quiet. True when a mark changed. Not per frame: on the
        /// reads' events and every <see cref="MarksPollSeconds"/>.
        /// </summary>
        bool ReadMarks()
        {
            if (_mark == null || markers == null)
                return false;

            var jobs = MapDispatch.Jobs;
            var jobItems = jobs.Status == MapJobsStatus.Ready ? jobs.Items : null;
            var warehouses = MapWarehouseStore.Current;
            var warehouseItems = warehouses.Status == MapWarehouseStatus.Ready ? warehouses.Items : null;
            var cities = MapCityStore.Current;
            var changed = false;
            for (var i = 0; i < markers.Length && i < _mark.Length; i++)
            {
                var id = markers[i] != null ? markers[i].CityId : null;
                var hasJobs = false;
                var hasWarehouse = false;
                if (!string.IsNullOrEmpty(id))
                {
                    for (var w = 0; warehouseItems != null && w < warehouseItems.Length && !hasWarehouse; w++)
                        hasWarehouse = warehouseItems[w].Owned && MapCities.Same(warehouseItems[w].CityId, id);
                    for (var j = 0; jobItems != null && j < jobItems.Length && !hasJobs; j++)
                        hasJobs = jobItems[j].InCategory(MapJobCategory.Available) && MapCities.Same(jobItems[j].OriginCityId, id);
                }

                // Ş10: closed only when the city read has arrived and says so; no read leaves every city as before.
                var locked = !_hidesLocks && !string.IsNullOrEmpty(id) && cities.TryGet(id, out var terms) && !terms.Open;
                var waits = _hidesLocks && !(hasWarehouse && cities.IsHeadquarters(id));
                var mark = waits ? MapCityMark.Quiet : MapCityMarks.Of(hasWarehouse, hasJobs, locked);
                if (_mark[i] == mark)
                    continue;
                _mark[i] = mark;
                changed = true;
            }

            return changed;
        }

        /// <summary>
        /// The selected city's two thin rings. The inner one is in place at once; the outer one spreads out from it
        /// once (<see cref="MapCityMarks.SpreadSeconds"/>) and stays. Nothing pulses afterwards. No allocation.
        /// </summary>
        void PlaceRings(float orthographicSize, float screenHeight)
        {
            var index = _selectedIndex;
            var show = index >= 0 && _individual != null && index < _individual.Length && _individual[index] && _shown[index] > 0.01f;
            if (!show)
            {
                if (_ringInner != null && _ringInner.enabled)
                    _ringInner.enabled = false;
                if (_ringOuter != null && _ringOuter.enabled)
                    _ringOuter.enabled = false;
                return;
            }

            if (_ringInner == null)
                _ringInner = NewRing("SelectedRingInner", MapCityMarks.InnerRing());
            if (_ringOuter == null)
                _ringOuter = NewRing("SelectedRingOuter", MapCityMarks.OuterRing());

            var shown = _shown[index];
            var world = _world[index];
            MapCityMarks.Spread(_spreadElapsed, !_spreading, out var spread, out var outerAlpha);
            var inner = MapMarkerLod.ScaleForPixels(MapCityMarks.InnerRingPoints * _point, orthographicSize, screenHeight);
            var outer = MapMarkerLod.ScaleForPixels(MapCityMarks.OuterRingPoints * _point * spread, orthographicSize, screenHeight);
            PlaceRing(_ringInner, world, inner, MapCityMarks.InnerRingAlpha * shown);
            PlaceRing(_ringOuter, world, outer, outerAlpha * shown);
        }

        static void PlaceRing(SpriteRenderer ring, Vector2 world, float scale, float alpha)
        {
            if (!ring.enabled)
                ring.enabled = true;
            var item = ring.transform;
            item.position = new Vector3(world.x, world.y, 0f);
            item.localScale = new Vector3(scale, scale, 1f);
            var color = MapCityMarks.Ring;
            color.a = alpha;
            ring.color = color;
        }

        /// <summary>
        /// Akış 8: the marker's lock (Material Symbols "lock"), made once per marker and never saved with the scene;
        /// hidden until the city read says the city is locked.
        /// </summary>
        static SpriteRenderer LockOf(MapCityMarker marker)
        {
            var existing = marker.transform.Find(LockName);
            if (existing != null && existing.TryGetComponent<SpriteRenderer>(out var found))
                return found;
            var item = new GameObject(LockName);
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(marker.transform, false);
            var renderer = item.AddComponent<SpriteRenderer>();
            renderer.sprite = UiIcons.Get(UiIcons.Lock);
            // Over its dot (20), with the rings, below the vehicles (22).
            renderer.sortingOrder = 21;
            renderer.color = MapCityMarks.LockInk;
            renderer.enabled = false;
            return renderer;
        }

        internal const string LockName = "Lock";

        /// <summary>The lock of marker <paramref name="index"/> (tests read whether it shows).</summary>
        internal SpriteRenderer LockOf(int index)
        {
            return _views != null && index >= 0 && index < _views.Length ? _views[index].Lock : null;
        }

        SpriteRenderer NewRing(string name, Sprite sprite)
        {
            var item = new GameObject(name);
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(transform, false);
            var ring = item.AddComponent<SpriteRenderer>();
            ring.sprite = sprite;
            // Above the dots (20), below the vehicles (22).
            ring.sortingOrder = 21;
            ring.enabled = false;
            return ring;
        }

        GroupMark RentGroup(int slot)
        {
            while (_groups.Count <= slot)
                _groups.Add(CreateGroup());
            return _groups[slot];
        }

        GroupMark CreateGroup()
        {
            var root = new GameObject("CityGroup");
            root.hideFlags = HideFlags.DontSave;
            root.transform.SetParent(transform, false);
            var icon = root.AddComponent<SpriteRenderer>();
            icon.sprite = _iconSprite;
            icon.sortingOrder = 20;
            icon.enabled = false;

            Text count = null;
            Font font = null;
            if (labels != null)
            {
                for (var i = 0; i < labels.Length; i++)
                {
                    if (labels[i] != null && labels[i].font != null)
                    {
                        font = labels[i].font;
                        break;
                    }
                }
            }

            if (labelRoot != null && font != null)
            {
                var textObject = new GameObject("GroupCount", typeof(RectTransform));
                textObject.hideFlags = HideFlags.DontSave;
                textObject.transform.SetParent(labelRoot, false);
                count = textObject.AddComponent<Text>();
                count.font = font;
                count.alignment = TextAnchor.MiddleCenter;
                count.raycastTarget = false;
                count.horizontalOverflow = HorizontalWrapMode.Overflow;
                count.verticalOverflow = VerticalWrapMode.Overflow;
                count.fontSize = 15;
                count.color = new Color(0.90f, 0.97f, 1f, 0.95f);
                var rect = count.rectTransform;
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(64f, 64f);
                textObject.SetActive(false);
            }

            return new GroupMark { Root = root, Icon = icon, Count = count };
        }

        void PlaceGroup(GroupMark group, Vector2 world, float orthographicSize, float screenHeight)
        {
            var scale = MapMarkerLod.ScaleForPixels(MapMarkerLod.AggregateScreenPixels, orthographicSize, screenHeight);
            group.Root.transform.position = new Vector3(world.x, world.y, 0f);
            group.Root.transform.localScale = new Vector3(scale, scale, 1f);
            if (group.Count == null)
                return;

            if (group.CaptionMembers != group.Members)
            {
                group.CaptionMembers = group.Members;
                group.Caption = group.Members.ToString();
                group.Count.text = group.Caption;
                group.InkReady = false;
            }

            if (_canvas == null && labelRoot != null)
                _canvas = labelRoot.GetComponentInParent<Canvas>();
            var canvasScale = _canvas != null && _canvas.scaleFactor > 0.01f ? _canvas.scaleFactor : 1f;
            var fontSize = Mathf.RoundToInt(14f / canvasScale);
            if (fontSize < 12)
                fontSize = 12;
            if (group.Count.fontSize != fontSize)
            {
                group.Count.fontSize = fontSize;
                group.InkReady = false;
            }

            if (!group.InkReady)
            {
                group.InkOffset = GlyphCenterOffset(group.Count);
                group.InkReady = true;
            }
        }

        internal static Vector2 GlyphCenterOffset(Text text)
        {
            if (text == null || text.font == null || string.IsNullOrEmpty(text.text))
                return Vector2.zero;

            var rect = text.rectTransform.rect;
            var area = rect.width > 1f && rect.height > 1f
                ? rect.size
                : text.rectTransform.sizeDelta;
            text.font.RequestCharactersInTexture(text.text, text.fontSize, text.fontStyle);
            var settings = text.GetGenerationSettings(area);
            var generator = text.cachedTextGenerator;
            generator.Populate(text.text, settings);
            var count = generator.vertexCount;
            if (count < 4)
                return Vector2.zero;

            var verts = generator.verts;
            var min = verts[0].position;
            var max = min;
            for (var i = 1; i < count; i++)
            {
                var position = verts[i].position;
                if (position.x < min.x)
                    min.x = position.x;
                if (position.y < min.y)
                    min.y = position.y;
                if (position.x > max.x)
                    max.x = position.x;
                if (position.y > max.y)
                    max.y = position.y;
            }

            return new Vector2((min.x + max.x) * 0.5f, (min.y + max.y) * 0.5f);
        }

        static void ApplyGroupFade(GroupMark group)
        {
            var visible = group.Shown > 0.01f;
            if (group.Icon != null)
            {
                if (group.Icon.enabled != visible)
                    group.Icon.enabled = visible;
                if (visible)
                    group.Icon.color = new Color(0.62f, 0.86f, 0.94f, 0.90f * group.Shown);
            }

            if (group.Count == null)
                return;

            if (group.Count.gameObject.activeSelf != visible)
                group.Count.gameObject.SetActive(visible);
            if (!visible || group.Count.rectTransform == null)
                return;

            var root = group.Count.rectTransform.parent as RectTransform;
            if (root != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(root, group.Screen, null, out var local))
            {
                local -= group.InkOffset;
                if ((group.Count.rectTransform.anchoredPosition - local).sqrMagnitude > 0.01f)
                    group.Count.rectTransform.anchoredPosition = local;
            }
            var color = group.Count.color;
            color.a = 0.95f * group.Shown;
            group.Count.color = color;
        }

        internal const float LabelScreenPixels = 14f;
        internal const float SelectedLabelScreenPixels = 16f;
        internal const float LabelClearRadius = MapCityLabelLod.ClearRadius;
        internal const float LabelMarkerGap = MapCityLabelLod.MarkerGap;
        internal const float LabelStackComfort = MapCityLabelLod.StackComfort;

        /// <summary>
        /// Canvas font size for a city plate. At the 1920×1080 reference and below,
        /// this stays on the authored 16/17 canvas floor so short landscapes keep
        /// about 14 screen pixels. Above that reference the old 14-pixel cap left a
        /// 3x framebuffer near 22 physical pixels. The size then grows with the
        /// square of the canvas scale, and is capped so the plate does not become huge.
        /// </summary>
        internal static int LabelFontSize(float canvasScale, bool selected)
        {
            var scale = canvasScale < 0.05f ? 1f : canvasScale;
            var target = selected ? SelectedLabelScreenPixels : LabelScreenPixels;
            var size = Mathf.RoundToInt(target / scale);
            var floor = selected ? 17 : 16;
            if (size < floor)
                size = floor;
            if (size > 48)
                size = 48;

            if (scale > 1.02f)
            {
                var grown = Mathf.RoundToInt(floor * scale * scale);
                if (grown > size)
                    size = grown;
                var cap = selected ? 46 : 42;
                if (size > cap)
                    size = cap;
            }

            return size;
        }

        internal static Rect LabelViewport(float width, float height, Rect safe, bool contextOpen)
        {
            return MapCommandLayout.Evaluate(width, height, LabelSafe(width, height, safe), contextOpen).Viewport;
        }

        /// <summary>The safe area the names are laid out in; an implausible one (an Editor view's) is the whole screen.</summary>
        static Rect LabelSafe(float width, float height, Rect safe)
        {
            var widthFits = safe.width >= width * 0.82f && safe.width <= width + 1.5f;
            var heightFits = safe.height >= height * 0.8f && safe.height <= height + 1.5f;
            var inside = safe.xMin >= -1f && safe.yMin >= -1f && safe.xMax <= width + 1.5f && safe.yMax <= height + 1.5f;
            return !widthFits || !heightFits || !inside
                ? new Rect(0f, 0f, Mathf.Max(1f, width), Mathf.Max(1f, height))
                : safe;
        }

        /// <summary>
        /// Screen pixels from a dot's centre to the near edge of its name: the dot's rim and a small gap; the
        /// selected city's name stands off its outer ring instead.
        /// </summary>
        internal static float NameReach(MapCityMark mark, bool selected, float point)
        {
            return selected
                ? (MapCityMarks.OuterRingPoints * 0.5f + MapCityMarks.NameGapPoints * 0.5f) * point
                : (MapCityMarks.ReachPoints(mark) * 0.5f + MapCityMarks.NameGapPoints) * point;
        }

        /// <summary>Screen pixels around every other city's dot that a name keeps clear: the largest plain dot and a gap.</summary>
        internal static float NameClearRadius(float point)
        {
            return (MapCityMarks.JobsPoints * 0.5f + MapCityMarks.ClearGapPoints) * point;
        }

        internal static Vector2 PlateAnchor(Vector2 marker, Vector2 half, int side)
        {
            return MapCityLabelLod.Anchor(marker, half, side);
        }

        internal bool TryLabelCenter(int index, out Vector2 screen)
        {
            if (_labelOpen == null || index < 0 || index >= _labelOpen.Length || !_labelOpen[index])
            {
                screen = default;
                return false;
            }

            screen = _labelCenter[index];
            return true;
        }

        /// <summary>
        /// Copies the screen rectangles of the city name plates placed by the last viewport pass (sea names keep
        /// clear of them). Nothing is copied when that pass was for another screen size. No allocation.
        /// </summary>
        internal int CopyLabelRects(int width, int height, Rect[] destination)
        {
            if (destination == null || _labelOpen == null || _labelCenter == null || _labelHalf == null)
                return 0;
            if (width != _lastWidth || height != _lastHeight)
                return 0;

            var count = 0;
            for (var i = 0; i < _labelOpen.Length && count < destination.Length; i++)
            {
                if (!_labelOpen[i])
                    continue;

                var center = _labelCenter[i];
                var half = _labelHalf[i];
                destination[count] = new Rect(center.x - half.x, center.y - half.y, half.x * 2f, half.y * 2f);
                count++;
            }

            return count;
        }

        internal static float GlowVisualScale(float authoredScale, bool selected)
        {
            var tight = authoredScale < MapMarkerLod.FullGlowScale - 0.05f;
            var factor = tight
                ? (selected ? 0.88f : 0.78f)
                : (selected ? 0.58f : 0.46f);
            return authoredScale * factor;
        }

        /// <summary>Counts the name placements: the region labels look again when the city names moved.</summary>
        internal int LabelsVersion { get; private set; }

        void PlaceLabels(int count, int width, int height, bool countryVisible, float size, float turkeyFrame)
        {
            LabelsVersion++;
            if (labels == null)
                return;

            var scale = MapHudLayout.CanvasScale(width, height);
            if (scale < 0.05f)
                scale = 1f;
            // Canvas units per design point: the names are sized like the rest of the interface (and capped on a
            // tablet), not by the old pixel rule.
            var unit = _point / scale;
            EnsureLabelCache();
            RefreshPlates(unit);
            RefreshOrder();
            var safe = PosedSafeArea ?? Screen.safeArea;
            var viewport = LabelViewport(width, height, safe, ContextOpen());
            var namesShell = Shell();
            if (namesShell != null)
                viewport = namesShell.KeepNamesOut(viewport);
            if (_canvas == null && labelRoot != null)
                _canvas = labelRoot.GetComponentInParent<Canvas>();
            var eventCamera = _canvas != null && _canvas.renderMode == RenderMode.ScreenSpaceCamera
                ? _canvas.worldCamera
                : null;

            _maxTier = MapCityLabelLod.MaxTier(size, turkeyFrame, _maxTier);
            var selected = -1;
            var n = labels.Length < count ? labels.Length : count;
            for (var i = 0; i < labels.Length; i++)
            {
                _eligible[i] = false;
                var label = labels[i];
                if (label == null || i >= n || markers[i] == null)
                    continue;

                var isSelected = markers[i].CityId == _selectedId;
                if (isSelected)
                    selected = i;
                if (!countryVisible || !_individual[i] || !ShowsLabel(i, count))
                    continue;
                if (!isSelected && !MapCityLabelLod.TierShows(_tier[i], markers[i].CityId == _facilityCityId, _maxTier))
                    continue;

                // No plate: the name itself, in design points. Big cities (and the warehouse city) white and
                // SemiBold, small ones smaller and dim; the selected city's name turns white and comes forward.
                var big = _tier[i] <= BigCityTier || markers[i].CityId == _facilityCityId;
                var style = isSelected ? SelectedName : (big ? UiType.MapCityStrong : UiType.MapCity);
                var color = isSelected ? SelectedName.Color : (big ? UiType.MapCityStrong.Color : SmallNameColor);
                var nameWidth = FitLabel(i, label, style, unit, color);
                _labelHalf[i] = new Vector2((nameWidth * 0.5f + NamePadPoints * unit) * scale, style.LineHeight(unit) * scale * 0.5f);
                var mark = _mark != null && i < _mark.Length ? _mark[i] : MapCityMark.Quiet;
                _reach[i] = NameReach(mark, isSelected, _point);
                _eligible[i] = true;
            }

            var clear = NameClearRadius(_point);
            MapCityLabelLod.Place(n, _screen, _eligible, _labelHalf, selected, _order, viewport, _labelSide, _labelOpen, _labelCenter, _obstacles, _obstacleCount, clear, _reach, MapCities.IndexOf(_facilityCityId));
            // No name under the top chips or the tab bar, not even the selected one pushed into the viewport.
            MapPlayArea.Chrome(width, height, LabelSafe(width, height, safe), _point, out _chrome[0], out _);
            var chromeCount = 1;
            if (_hasTabBar)
                _chrome[chromeCount++] = _tabBarRect;
            // Owner, 22 Dec: nor under an open panel, or cut at its edge.
            chromeCount = MapPanelCover.Collect(gameObject.scene, width, height, _chrome, chromeCount);
            MapCityLabelLod.HideUnderChrome(n, _labelOpen, _labelCenter, _labelHalf, _labelSide, _chrome, chromeCount);
            for (var i = n; i < labels.Length; i++)
                _labelOpen[i] = false;

            for (var i = 0; i < labels.Length; i++)
            {
                var label = labels[i];
                if (label == null)
                    continue;

                SetLabelVisible(label, _labelOpen[i]);
                if (!_labelOpen[i] || labelRoot == null)
                    continue;

                if (i == selected)
                    Front(label).SetAsLastSibling();

                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(labelRoot, _labelCenter[i], eventCamera, out var local))
                {
                    var plate = label.rectTransform.parent as RectTransform;
                    if (plate != null && plate != labelRoot)
                        plate.anchoredPosition = local;
                    else
                        label.rectTransform.anchoredPosition = local;
                }
            }
        }

        /// <summary>Re-sorts the label priority when the facility city changes (not per frame).</summary>
        void RefreshOrder()
        {
            if (_orderReady && _storeVersion == MapWarehouseStore.Version)
                return;

            _storeVersion = MapWarehouseStore.Version;
            var facility = FacilityCityId();
            _facilityCityId = facility;
            _orderReady = true;
            var cities = MapCities.All;
            var count = labels.Length;
            for (var i = 0; i < count; i++)
            {
                var index = markers != null && i < markers.Length && markers[i] != null ? MapCities.IndexOf(markers[i].CityId) : -1;
                _tier[i] = index >= 0 ? cities[index].Tier : 4;
            }

            if (count == cities.Length && MarkersInCatalogOrder())
            {
                MapCityLabelLod.PriorityOrder(cities, facility, _order);
                return;
            }

            // A partial scene (tests, a scene made before İ2 outside play mode): rank what is there by tier.
            for (var i = 0; i < count; i++)
                _order[i] = i;
            for (var i = 1; i < count; i++)
            {
                var item = _order[i];
                var j = i - 1;
                while (j >= 0 && _tier[_order[j]] > _tier[item])
                {
                    _order[j + 1] = _order[j];
                    j--;
                }

                _order[j + 1] = item;
            }
        }

        bool MarkersInCatalogOrder()
        {
            var cities = MapCities.All;
            for (var i = 0; i < cities.Length; i++)
            {
                if (markers[i] == null || markers[i].CityId != cities[i].Id)
                    return false;
            }

            return true;
        }

        /// <summary>The player's facility (warehouse) city, canonical; its name shows at every country zoom.</summary>
        static string FacilityCityId()
        {
            if (!MapWarehouseStore.TryHeld(out var snapshot))
                return null;
            var items = snapshot.Items;
            if (items == null)
                return null;
            for (var i = 0; i < items.Length; i++)
            {
                var index = MapCities.IndexOf(items[i].CityId);
                if (index >= 0)
                    return MapCities.All[index].Id;
            }

            return null;
        }

        /// <summary>
        /// The screen rectangles city names keep clear of: the bottom-left transport button and, while open, its
        /// list (owner fb8 6: the button covered İzmir), as the shell last placed them. No allocation.
        /// </summary>
        void CollectObstacles(int width, int height)
        {
            _obstacleCount = 0;
            var shell = Shell();
            if (shell != null)
            {
                if (shell.TryTransportScreenRects(width, height, out var button, out var list))
                {
                    _obstacles[_obstacleCount++] = button;
                    if (list.width > 0f && list.height > 0f)
                        _obstacles[_obstacleCount++] = list;
                }

                if (shell.TryStatusScreenRect(width, height, out var chip))
                    _obstacles[_obstacleCount++] = chip;
            }

            // The open road event chip (owner, 20 Dec): no name reads under it; the names move aside or hide.
            if (mapCamera != null)
            {
                var eye = mapCamera.transform.position;
                var routes = MapRouteLayer.Current;
                if (routes != null && routes.gameObject.scene == gameObject.scene && routes.TryWatched(new Vector2(eye.x, eye.y), mapCamera.orthographicSize, width, height, out var watched))
                    _obstacles[_obstacleCount++] = watched;
                if (MapRoadEventChip.TryCovered(gameObject.scene, new Vector2(eye.x, eye.y), mapCamera.orthographicSize, width, height, out var covered))
                    _obstacles[_obstacleCount++] = covered;
            }

            // The tab bar as the shell last laid it out; in play mode, before the shell is found or the bar is laid
            // out for this screen, where the bar's own layout puts it (MapPlayArea.Chrome), so a name never sits
            // under it while the lookup catches up (owner, 21 Dec).
            _hasTabBar = shell != null && shell.TryTabBarScreenRect(width, height, out _tabBarRect);
            if (!_hasTabBar && Application.isPlaying)
            {
                var safe = LabelSafe(width, height, PosedSafeArea ?? Screen.safeArea);
                MapPlayArea.Chrome(width, height, safe, UiScale.Screen(height), out _, out _tabBarRect);
                _hasTabBar = true;
            }

            if (_hasTabBar)
                _obstacles[_obstacleCount++] = _tabBarRect;

            _obstacleCount = MapPanelCover.Collect(gameObject.scene, width, height, _obstacles, _obstacleCount);
            _obstacleCount = MapRoadMomentBubble.Collect(gameObject.scene, width, height, _obstacles, _obstacleCount);

            // Road event icons, where the sea names already keep off them.
            var events = MapRoadEventLayer.Current;
            if (events == null || events.ShownCount <= 0 || mapCamera == null || events.gameObject.scene != gameObject.scene)
                return;

            var position = mapCamera.transform.position;
            var center = new Vector2(position.x, position.y);
            var units = MapMarkerLod.UnitsPerPixel(mapCamera.orthographicSize, height);
            for (var i = 0; i < events.ShownCount && _obstacleCount < _obstacles.Length; i++)
            {
                if (!events.VisibleAt(i))
                    continue;
                var icon = events.MiddleAt(i);
                var at = MapMarkerLod.ToScreen(new Vector2(icon.x, icon.y), center, units, width, height);
                var pixels = events.PixelsAt(i);
                _obstacles[_obstacleCount++] = MapWaterLabelLayer.EventRect(at, pixels);
            }
        }

        /// <summary>True when the transport control moved, opened or closed since the names were last placed.</summary>
        bool ObstaclesMoved()
        {
            if (_obstacleCount != _placedObstacleCount)
                return true;
            for (var i = 0; i < _obstacleCount; i++)
            {
                if (_obstacles[i] != _placedObstacles[i])
                    return true;
            }

            return false;
        }

        /// <summary>The screen rectangle of a city's name plate from the last placement; false when it is hidden.</summary>
        internal bool TryLabelRect(string cityId, out Rect rect)
        {
            rect = default;
            if (markers == null || _labelOpen == null || _labelCenter == null || _labelHalf == null)
                return false;
            for (var i = 0; i < markers.Length && i < _labelOpen.Length; i++)
            {
                if (markers[i] == null || markers[i].CityId != cityId || !_labelOpen[i])
                    continue;
                var center = _labelCenter[i];
                var half = _labelHalf[i];
                rect = new Rect(center.x - half.x, center.y - half.y, half.x * 2f, half.y * 2f);
                return true;
            }

            return false;
        }

        bool ContextOpen()
        {
            var shell = Shell();
            return shell != null && shell.ContextOpen;
        }

        /// <summary>Where the names stop while the Fleet panel is open (<see cref="MapCommandShell.KeepNamesOut"/>).</summary>
        float NamesEdge()
        {
            var shell = Shell();
            return shell != null ? shell.NamesEdge : float.PositiveInfinity;
        }

        MapCommandShell Shell()
        {
            if (_shell != null)
                return _shell;

            if (labelRoot == null)
                return null;

            // The shell attaches itself to the canvas after the scene loads, so the first look can come too early.
            // Remembering that miss for good left the names placed over the whole screen, under the right-hand
            // panel too (found in visual identity step 5, when the panel became glass). Look again, a few times a
            // second at most, until it is there.
            var frame = Time.frameCount;
            // A count that went back (Play entered with Reload Domain off) is a reason to look again, not to wait.
            if (_shellSearched && frame >= _shellSearchFrame && frame - _shellSearchFrame < ShellSearchFrames)
                return null;

            _shellSearched = true;
            _shellSearchFrame = frame;
            var canvas = labelRoot.GetComponentInParent<Canvas>();
            if (canvas != null)
                _shell = canvas.GetComponentInChildren<MapCommandShell>(true);
            return _shell;
        }

        void EnsureLabelCache()
        {
            if (labels == null)
                return;
            if (_labelOpen != null && _labelOpen.Length == labels.Length)
                return;

            var count = labels.Length;
            _labelCenter = new Vector2[count];
            _labelHalf = new Vector2[count];
            _labelOpen = new bool[count];
            _fittedFont = new int[count];
            _fittedWidth = new float[count];
            _fittedText = new string[count];
            _plates = new Image[count];
            _nameEdges = new Outline[count];
            _reach = new float[count];
            _labelSide = new int[count];
            _eligible = new bool[count];
            _order = new int[count];
            _tier = new int[count];
            _orderReady = false;
            for (var i = 0; i < count; i++)
                _labelSide[i] = -1;
        }

        /// <summary>
        /// The names have no plate (visual identity step 6): the scene's plate image is switched off and the name
        /// gets a thin dark edge so it reads on any part of the map. The plate object stays: it carries the name.
        /// </summary>
        void RefreshPlates(float unit)
        {
            if (labels == null || _plates == null)
                return;

            var edge = Mathf.Max(0.75f, NameEdgePoints * unit);
            for (var i = 0; i < labels.Length && i < _plates.Length; i++)
            {
                var label = labels[i];
                if (label == null)
                    continue;
                if (_plates[i] == null && label.transform.parent != null && label.transform.parent != labelRoot)
                    _plates[i] = label.transform.parent.GetComponent<Image>();
                if (_plates[i] != null && _plates[i].enabled)
                {
                    _plates[i].raycastTarget = false;
                    _plates[i].enabled = false;
                    var accent = _plates[i].GetComponent<Outline>();
                    if (accent != null)
                        accent.enabled = false;
                }

                if (_nameEdges[i] == null)
                {
                    _nameEdges[i] = label.GetComponent<Outline>();
                    if (_nameEdges[i] == null)
                    {
                        _nameEdges[i] = label.gameObject.AddComponent<Outline>();
                        _nameEdges[i].hideFlags = HideFlags.DontSave;
                    }

                    _nameEdges[i].useGraphicAlpha = true;
                    _nameEdges[i].effectColor = NameEdgeColor;
                }

                var distance = _nameEdges[i].effectDistance;
                if (Mathf.Abs(distance.x - edge) > 0.01f)
                    _nameEdges[i].effectDistance = new Vector2(edge, -edge);
            }
        }

        /// <summary>The object that carries a name on the canvas: its (invisible) plate, or the name itself.</summary>
        Transform Front(Text label)
        {
            var parent = label.transform.parent;
            return parent != null && parent != labelRoot ? parent : label.transform;
        }

        /// <summary>Writes the style on the name and returns the name's width in canvas units.</summary>
        float FitLabel(int index, Text label, UiTextStyle style, float unit, Color color)
        {
            var font = UiFonts.For(style.SemiBold);
            if (font != null && label.font != font)
                label.font = font;
            // Barlow SemiBold is its own font; a synthetic bold on top of it would smear the letters.
            if (label.fontStyle != FontStyle.Normal)
                label.fontStyle = FontStyle.Normal;
            label.resizeTextForBestFit = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            var fontSize = style.FontSize(unit);
            if (label.fontSize != fontSize)
                label.fontSize = fontSize;
            if (label.color != color)
                label.color = color;
            var text = MeasuredLabelWidth(index, label, style.SemiBold);
            var width = text + NamePadPoints * unit * 2f;
            var height = style.LineHeight(unit);
            var plate = label.rectTransform.parent as RectTransform;
            if (plate != null && plate != labelRoot)
            {
                var size = plate.sizeDelta;
                if (Mathf.Abs(size.x - width) > 0.5f || Mathf.Abs(size.y - height) > 0.5f)
                    plate.sizeDelta = new Vector2(width, height);
            }

            return text;
        }

        float MeasuredLabelWidth(int index, Text label, bool semiBold)
        {
            var text = label.text;
            if (string.IsNullOrEmpty(text))
                return label.fontSize * 2f;
            // One cached width per name; the key is the size and the weight it was measured at.
            var key = label.fontSize * 2 + (semiBold ? 1 : 0);
            if (_fittedFont[index] == key && _fittedText[index] == text)
                return _fittedWidth[index];

            var width = label.preferredWidth;
            var cap = label.fontSize * text.Length * 1.2f;
            var floor = label.fontSize * text.Length * 0.42f;
            if (width < floor || width > cap)
                width = text.Length * label.fontSize * 0.62f;
            _fittedFont[index] = key;
            _fittedText[index] = text;
            _fittedWidth[index] = width;
            return width;
        }

        bool ShowsLabel(int index, int count)
        {
            if (markers[index].CityId == _selectedId)
                return true;

            for (var i = 0; i < count; i++)
            {
                if (i == index || !_individual[i])
                    continue;

                if (markers[i] == null || markers[i].CityId != _selectedId)
                    continue;

                var distance = Vector2.Distance(_screen[index], _screen[i]);
                if (distance < 72f)
                    return false;
            }

            return true;
        }

        static void SetLabelVisible(Text label, bool visible)
        {
            var parent = label.transform.parent;
            var target = parent != null && parent.name.StartsWith("Plate_", System.StringComparison.Ordinal)
                ? parent.gameObject
                : label.gameObject;
            if (target.activeSelf != visible)
                target.SetActive(visible);
        }

        struct MarkerView
        {
            public MapCityMarker Marker;
            public SpriteRenderer Core;
            public SpriteRenderer Glow;
            public SpriteRenderer Lock;
        }

        sealed class GroupMark
        {
            public GameObject Root;
            public SpriteRenderer Icon;
            public Text Count;
            public int Members;
            public int CaptionMembers = -1;
            public string Caption = string.Empty;
            public Vector2 InkOffset;
            public bool InkReady;
            public Vector2 Screen;
            public float Shown;
            public bool Active;

            public void DestroyMark()
            {
                if (Root != null)
                    DestroyObject(Root);
                if (Count != null)
                    DestroyObject(Count.gameObject);
            }

            static void DestroyObject(UnityEngine.Object target)
            {
                if (target == null)
                    return;
                if (Application.isPlaying)
                    Destroy(target);
                else
                    DestroyImmediate(target);
            }
        }

        sealed class Binding
        {
            public string CityId;
            public LocalizedString Source;
            public string Value = string.Empty;
            public LocalizedString.ChangeHandler Handler;
        }
    }
}
