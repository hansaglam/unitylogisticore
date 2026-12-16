using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// The 81 province markers (İ2). At world scale they collapse into count badges.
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
        Outline[] _accents;
        int[] _labelSide;
        MapCommandShell _shell;
        bool _shellSearched;
        int _shellSearchFrame;
        bool _placedContextOpen;
        const int ShellSearchFrames = 20;
        // Map controls the city names keep clear of (fb8 6): the transport button and its open list.
        readonly Rect[] _obstacles = new Rect[2];
        readonly Rect[] _placedObstacles = new Rect[2];
        int _obstacleCount;
        int _placedObstacleCount = -1;
        bool[] _eligible;
        int[] _order;
        int[] _tier;
        int _maxTier = 2;
        string _facilityCityId;
        bool _orderReady;
        int _storeVersion;

        public string SelectedId => _selectedId;
        public int MarkerCount => markers == null ? 0 : markers.Length;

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
        }

        void LateUpdate()
        {
            ApplyViewport(Screen.width, Screen.height, snap: false);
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

            var best = MapMarkerLod.MarkerHitPixels * MapMarkerLod.MarkerHitPixels;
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
            if (!snap && !_fading && !_namesChanged &&
                position == _lastCameraPosition &&
                Mathf.Approximately(size, _lastSize) &&
                width == _lastWidth &&
                height == _lastHeight &&
                !ObstaclesMoved() &&
                ContextOpen() == _placedContextOpen)
            {
                return;
            }

            // The names keep out of the right-hand panel: place them again when it opens or closes, even when the
            // camera stays where it was.
            _placedContextOpen = ContextOpen();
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
            for (var i = 0; i < count; i++)
            {
                var marker = markers[i];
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

            PlaceLabels(count, width, height, size <= turkeyFrame * 1.35f, size, turkeyFrame);
        }

        void SetSelected(string cityId)
        {
            _selectedId = cityId;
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

            var nearest = MapMarkerLod.NearestPixels(_screen, _screen.Length, index);
            var core = MapMarkerLod.CorePixels(nearest);
            var selected = view.Marker.CityId == _selectedId;
            var scale = MapMarkerLod.ScaleForPixels(core * (selected ? MapMarkerLod.SelectedMultiplier : 1f), orthographicSize, screenHeight);
            view.Marker.transform.localScale = new Vector3(scale, scale, 1f);
            if (view.Glow != null)
            {
                var glowScale = GlowVisualScale(MapMarkerLod.GlowScale(core), selected);
                view.Glow.transform.localScale = new Vector3(glowScale, glowScale, 1f);
            }

            var shown = _shown[index];
            var visible = shown > 0.01f;
            Paint(view.Core, selected, false, shown, visible);
            Paint(view.Glow, selected, true, shown, visible);
        }

        static void Paint(SpriteRenderer renderer, bool selected, bool glow, float shown, bool visible)
        {
            if (renderer == null)
                return;

            if (renderer.enabled != visible)
                renderer.enabled = visible;
            if (!visible)
                return;

            Color color;
            if (glow)
            {
                color = selected
                    ? new Color(0.16f, 0.58f, 0.70f, 0.30f)
                    : new Color(0.10f, 0.50f, 0.62f, 0.18f);
            }
            else
            {
                color = selected
                    ? new Color(0.74f, 0.92f, 0.97f, 1f)
                    : new Color(0.20f, 0.74f, 0.86f, 1f);
            }

            color.a *= shown;
            renderer.color = color;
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
            var widthFits = safe.width >= width * 0.82f && safe.width <= width + 1.5f;
            var heightFits = safe.height >= height * 0.8f && safe.height <= height + 1.5f;
            var inside = safe.xMin >= -1f && safe.yMin >= -1f && safe.xMax <= width + 1.5f && safe.yMax <= height + 1.5f;
            if (!widthFits || !heightFits || !inside)
                safe = new Rect(0f, 0f, Mathf.Max(1f, width), Mathf.Max(1f, height));

            return MapCommandLayout.Evaluate(width, height, safe, contextOpen).Viewport;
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

        void PlaceLabels(int count, int width, int height, bool countryVisible, float size, float turkeyFrame)
        {
            if (labels == null)
                return;

            var scale = MapHudLayout.CanvasScale(width, height);
            if (scale < 0.05f)
                scale = 1f;
            EnsureLabelCache();
            RefreshPlates();
            RefreshOrder();
            var viewport = LabelViewport(width, height, PosedSafeArea ?? Screen.safeArea, ContextOpen());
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

                var fontSize = LabelFontSize(scale, isSelected);
                var plateWidth = FitLabel(i, label, fontSize, isSelected);
                _labelHalf[i] = new Vector2(plateWidth * scale * 0.5f, (fontSize + 10f) * scale * 0.5f);
                label.color = isSelected
                    ? new Color(0.82f, 0.97f, 1f, 1f)
                    : new Color(0.96f, 0.98f, 1f, 1f);
                _eligible[i] = true;
            }

            MapCityLabelLod.Place(n, _screen, _eligible, _labelHalf, selected, _order, viewport, _labelSide, _labelOpen, _labelCenter, _obstacles, _obstacleCount);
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
            if (shell == null || !shell.TryTransportScreenRects(width, height, out var button, out var list))
                return;
            _obstacles[_obstacleCount++] = button;
            if (list.width > 0f && list.height > 0f)
                _obstacles[_obstacleCount++] = list;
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
            if (_shellSearched && frame - _shellSearchFrame < ShellSearchFrames)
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
            _accents = new Outline[count];
            _labelSide = new int[count];
            _eligible = new bool[count];
            _order = new int[count];
            _tier = new int[count];
            _orderReady = false;
            for (var i = 0; i < count; i++)
                _labelSide[i] = -1;
        }

        void RefreshPlates()
        {
            if (labels == null || _plates == null)
                return;

            for (var i = 0; i < labels.Length && i < _plates.Length; i++)
            {
                if (_plates[i] == null && labels[i] != null && labels[i].transform.parent != null)
                    _plates[i] = labels[i].transform.parent.GetComponent<Image>();
                if (_plates[i] == null || _accents == null || i >= _accents.Length || _accents[i] != null)
                    continue;

                _accents[i] = _plates[i].GetComponent<Outline>();
                if (_accents[i] != null)
                    continue;

                _accents[i] = _plates[i].gameObject.AddComponent<Outline>();
                _accents[i].hideFlags = HideFlags.DontSave;
                _accents[i].useGraphicAlpha = true;
                _accents[i].effectDistance = new Vector2(1f, -1f);
            }
        }

        float FitLabel(int index, Text label, int fontSize, bool selected)
        {
            label.fontStyle = FontStyle.Bold;
            label.resizeTextForBestFit = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            if (label.fontSize != fontSize)
                label.fontSize = fontSize;
            var width = MeasuredLabelWidth(index, label) + 20f;
            var minimum = fontSize * 2.4f;
            var maximum = fontSize * 12f;
            if (width < minimum)
                width = minimum;
            if (width > maximum)
                width = maximum;
            var height = fontSize + 10f;
            var plate = label.rectTransform.parent as RectTransform;
            if (plate != null && plate != labelRoot)
            {
                var size = plate.sizeDelta;
                if (Mathf.Abs(size.x - width) > 0.5f || Mathf.Abs(size.y - height) > 0.5f)
                    plate.sizeDelta = new Vector2(width, height);
            }

            if (_plates != null && index < _plates.Length && _plates[index] != null)
            {
                _plates[index].raycastTarget = false;
                var plateColor = selected ? MapHudPalette.ButtonActive : MapHudPalette.Card;
                if (_plates[index].color != plateColor)
                    _plates[index].color = plateColor;
                if (_accents != null && index < _accents.Length && _accents[index] != null)
                {
                    var edge = selected ? MapHudPalette.Accent : MapHudPalette.Rule;
                    if (_accents[index].effectColor != edge)
                        _accents[index].effectColor = edge;
                }
            }

            return width;
        }

        float MeasuredLabelWidth(int index, Text label)
        {
            var text = label.text;
            if (string.IsNullOrEmpty(text))
                return label.fontSize * 2f;
            if (_fittedFont[index] == label.fontSize && _fittedText[index] == text)
                return _fittedWidth[index];

            var width = label.preferredWidth;
            var cap = label.fontSize * text.Length * 1.2f;
            var floor = label.fontSize * text.Length * 0.42f;
            if (width < floor || width > cap)
                width = text.Length * label.fontSize * 0.62f;
            _fittedFont[index] = label.fontSize;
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
