using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// Pooled sea and ocean names. Objects are created at runtime and are not saved into the scene. Touches pass
    /// through. Placement is geographic (<see cref="MapWaterLabels"/>): big seas sit in the middle of the visible
    /// sea, wide and letter-spaced (<see cref="MapTrackedText"/>); the Aegean and Marmara sit between the islands.
    /// Names keep clear of country names, city markers and plates, route lines (deliveries and the route preview),
    /// the grey road network while it shows (<see cref="MapWaterRoadLines"/>; Marmara passes state roads, not
    /// motorways) and road-event icons. Scene references
    /// are looked up once and cached, every buffer is made once, so a frame allocates nothing.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(80)]
    public sealed class MapWaterLabelLayer : MonoBehaviour
    {
        public readonly struct Placed
        {
            public readonly string Id;
            public readonly string Text;
            public readonly Vector2 Screen;
            public readonly Rect Bounds;
            public readonly bool Raycast;
            public readonly int FontSize;
            public readonly float Tracking;
            public readonly int Place;
            public readonly int Position;

            public Placed(string id, string text, Vector2 screen, Rect bounds, bool raycast)
                : this(id, text, screen, bounds, raycast, 0, 0f, 0, 0)
            {
            }

            public Placed(
                string id,
                string text,
                Vector2 screen,
                Rect bounds,
                bool raycast,
                int fontSize,
                float tracking,
                int place,
                int position)
            {
                Id = id;
                Text = text;
                Screen = screen;
                Bounds = bounds;
                Raycast = raycast;
                FontSize = fontSize;
                Tracking = tracking;
                Place = place;
                Position = position;
            }
        }

        /// <summary>Route polylines the names avoid: every delivery slot plus the route preview's options.</summary>
        const int LineSlots = MapRouteLayer.MaxRoutes + MapRoutePreview.MaxOptions;

        /// <summary>Scene lookups for optional parts (routes, road events…) after the camera is found.</summary>
        const int MaxSearches = 10;

        /// <summary>Extra pixels around a road-event icon.</summary>
        public const float EventPad = 4f;

        RectTransform _root;
        Canvas _canvas;
        Text[] _texts;
        MapTrackedText[] _tracks;
        int[] _slotWater;
        int[] _slotFont;
        Vector2[] _world;
        Vector2[] _screen;
        Vector2[] _from;
        Vector2[] _to;
        float[] _measured;
        string[] _names;
        int[] _fonts;
        Text _measure;
        int _measuredFont = -1;
        float _measuredScale = -1f;
        string _measuredLocale = string.Empty;
        int[] _chosen;
        Rect[] _occupied;
        Rect[] _blockers;
        MapCountryLabelLayer.Placed[] _countryPlaced;
        bool[] _cityTogether;
        int[] _cityParent;
        Rect[] _cityObstacles;
        Rect[] _plates;
        Vector2[] _lineWorld;
        Vector2[] _lineScreen;
        int[] _lineStart;
        int[] _lineLength;
        int[] _lineCount;
        string[] _lineKey;
        Rect[] _lineBounds;
        bool[] _lineStateRoad;
        MapWaterRoadLines _roads;
        int _roadCount;
        Vector2 _roadCenter;
        float _roadUnits = -1f;
        int _roadWidth;
        int _roadHeight;
        int _previewVersion = -1;
        int _count;
        float _heldZoom = -1f;
        float _heldSize = -1f;
        string _locale = string.Empty;
        bool _built;

        Camera _camera;
        MapCameraRig _rig;
        MapCommandShell _shell;
        MapMarkerLayer _markers;
        MapRouteLayer _routes;
        MapRoadEventLayer _events;
        MapCountryLabelLayer _countries;
        int _searchedFrame = -1000;
        int _searches;

        public int VisibleCount => _count;
        public float Zoom => _heldZoom;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetHook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            var active = SceneManager.GetActiveScene();
            if (active.IsValid())
                Attach(active);
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Attach(scene);
        }

        public static MapWaterLabelLayer Attach(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                return null;
            if (scene.path != AppNavigation.MapScenePath && scene.name != AppNavigation.MapSceneName)
                return null;

            var roots = scene.GetRootGameObjects();
            Canvas canvas = null;
            for (var i = 0; i < roots.Length; i++)
            {
                var existing = roots[i].GetComponentInChildren<MapWaterLabelLayer>(true);
                if (existing != null)
                    return existing;

                if (canvas == null)
                    canvas = roots[i].GetComponentInChildren<Canvas>(true);
            }

            if (canvas == null)
                return null;

            var safe = canvas.GetComponentInChildren<SafeAreaRect>(true);
            var parent = safe != null ? safe.transform as RectTransform : canvas.transform as RectTransform;
            if (parent == null)
                return null;

            var item = new GameObject("WaterLabels", typeof(RectTransform));
            item.hideFlags = HideFlags.DontSave;
            item.SetActive(false);
            var layer = item.AddComponent<MapWaterLabelLayer>();
            if (item.scene != scene)
                SceneManager.MoveGameObjectToScene(item, scene);
            item.transform.SetParent(parent, false);
            MapCommandShell.KeepUnderShell(item.transform);
            item.SetActive(true);
            return layer;
        }

        void Awake()
        {
            Build();
        }

        void LateUpdate()
        {
            if (!Application.isPlaying || _canvas == null)
                return;

            // A missing reference is looked for again at most once a second, and only a few times once the camera
            // is found (a scene may lack an optional part), so frames do not allocate.
            if (_camera == null || _routes == null || _markers == null || _events == null || _shell == null || _countries == null)
            {
                if ((_camera == null || _searches < MaxSearches) && Time.frameCount - _searchedFrame >= 60)
                    FindSceneParts();
            }

            if (_camera == null)
                return;

            RefreshNow(Screen.width, Screen.height, Screen.safeArea, LocaleService.CurrentCode, _shell != null && _shell.ContextOpen);
        }

        public int CopyPlaced(Placed[] destination)
        {
            if (destination == null || _texts == null)
                return 0;

            var count = _count < destination.Length ? _count : destination.Length;
            var waters = MapWaterCatalog.All;
            for (var i = 0; i < count; i++)
            {
                var text = _texts[i];
                var water = _slotWater[i];
                var id = water >= 0 && water < waters.Length ? waters[water].Id : string.Empty;
                destination[i] = new Placed(
                    id,
                    text != null ? text.text : string.Empty,
                    water >= 0 && water < _screen.Length ? _screen[water] : Vector2.zero,
                    _occupied != null && i < _occupied.Length ? _occupied[i] : new Rect(),
                    text != null && text.raycastTarget,
                    _slotFont[i],
                    MapWaterLabels.TrackingOf(water),
                    MapWaterLabels.PlaceOf(water),
                    MapWaterLabels.PositionOf(water));
            }

            return count;
        }

        /// <summary>
        /// Places the names for a posed screen. Looks the scene's camera, shell, markers, routes and road events
        /// up again (tests attach them in any order); the player's frame loop uses the cached ones.
        /// </summary>
        public int Refresh(int width, int height, Rect safe, string locale, bool contextOpen)
        {
            Build();
            FindSceneParts();
            return RefreshNow(width, height, safe, locale, contextOpen);
        }

        int RefreshNow(int width, int height, Rect safe, string locale, bool contextOpen)
        {
            Build();
            if (_texts == null || width < 2 || height < 2 || _camera == null)
            {
                _count = 0;
                HideAll();
                return 0;
            }

            var camera = _camera;
            var aspect = width / (float)height;
            var size = camera.orthographicSize;
            var center = new Vector2(camera.transform.position.x, camera.transform.position.y);
            var worldSize = MapFrames.MaximumOrthographicSize(aspect);
            var rawZoom = MapWaterLabels.Zoom(size, worldSize);
            var zoom = MapWaterLabels.HoldZoom(_heldZoom, _heldSize, size, rawZoom);
            _heldZoom = zoom;
            _heldSize = size;

            var metrics = MapCommandLayout.Evaluate(width, height, safe, contextOpen);
            var scale = MapHudLayout.CanvasScale(width, height);
            if (scale < 0.05f)
                scale = 1f;
            var fontSize = BaseFontSize(scale);
            var canvasScale = _canvas != null && _canvas.scaleFactor > 0.05f ? _canvas.scaleFactor : scale;
            var glyph = fontSize * canvasScale * MapWaterLabels.GlyphFactor;
            var line = fontSize * canvasScale * MapWaterLabels.LineFactor;
            var units = MapMarkerLod.UnitsPerPixel(size, height);
            for (var i = 0; i < _world.Length; i++)
                _screen[i] = MapMarkerLod.ToScreen(_world[i], center, units, width, height);
            MapWaterLabels.ProjectPlaces(center, units, width, height, _from, _to);

            var language = string.IsNullOrEmpty(locale) ? LocaleCodes.English : locale;
            EnsureNames(language, fontSize, canvasScale);
            var scope = _rig != null ? _rig.Scope : MapScope.World;
            var blockerCount = CollectBlockers(center, size, width, height, canvasScale, aspect, units, safe);
            var lines = CollectLines(center, size, units, width, height);

            _count = MapWaterLabels.Choose(
                zoom,
                scope,
                _from,
                _to,
                _names,
                glyph,
                _measured,
                line,
                _shell != null ? _shell.KeepNamesOut(metrics.Viewport) : metrics.Viewport,
                _blockers,
                blockerCount,
                lines,
                _chosen,
                _occupied);

            var languageChanged = _locale != language;
            _locale = language;
            var eventCamera = _canvas != null && _canvas.renderMode == RenderMode.ScreenSpaceCamera
                ? _canvas.worldCamera
                : null;
            for (var slot = 0; slot < _texts.Length; slot++)
            {
                var text = _texts[slot];
                if (text == null)
                    continue;

                if (slot >= _count)
                {
                    if (text.gameObject.activeSelf)
                        text.gameObject.SetActive(false);
                    _slotWater[slot] = -1;
                    continue;
                }

                var water = _chosen[slot];
                if (!text.gameObject.activeSelf)
                    text.gameObject.SetActive(true);
                var entryFont = _fonts[water];
                if (text.fontSize != entryFont)
                    text.fontSize = entryFont;
                _slotFont[slot] = entryFont;
                if (languageChanged || _slotWater[slot] != water)
                {
                    text.text = _names != null && water < _names.Length ? _names[water] : MapWaterLabels.Name(MapWaterCatalog.All[water], language);
                    _slotWater[slot] = water;
                }

                if (_tracks[slot] != null)
                    _tracks[slot].Spacing = MapWaterLabels.TrackingOf(water) / canvasScale;

                var bounds = _occupied[slot];
                var textWidth = bounds.width - MapCountryLabels.CollisionGapX * 2f;
                var textHeight = bounds.height - MapCountryLabels.CollisionGapY * 2f;
                text.rectTransform.sizeDelta = new Vector2(textWidth / canvasScale, textHeight / canvasScale);
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, bounds.center, eventCamera, out var local))
                    text.rectTransform.anchoredPosition = local;
            }

            return _count;
        }

        /// <summary>The base water font size in canvas units (the Aegean's; big seas and Marmara scale it).</summary>
        public static int BaseFontSize(float canvasScale)
        {
            return Mathf.Max(14, Mathf.RoundToInt(MapMarkerLayer.LabelFontSize(canvasScale, false) * MapWaterLabels.FontScale));
        }

        int CollectBlockers(Vector2 center, float size, int width, int height, float canvasScale, float aspect, float units, Rect safe)
        {
            var count = 0;
            var countries = _countries;
            if (countries != null && _countryPlaced != null)
            {
                var placed = countries.CopyPlaced(_countryPlaced);
                for (var i = 0; i < placed && count < _blockers.Length; i++)
                {
                    _blockers[count] = _countryPlaced[i].Bounds;
                    count++;
                }
            }

            MapFrames.Turkey(out var turkeyMin, out var turkeyMax);
            MapViewMath.Fit(turkeyMin, turkeyMax, aspect, MapFrames.TurkeyFocusPadding, out _, out var turkeyFrame);
            var cities = MapCountryLabels.CityObstacles(
                center,
                size,
                width,
                height,
                turkeyFrame,
                canvasScale,
                _cityTogether,
                _cityParent,
                _cityObstacles);
            for (var i = 0; i < cities && count < _blockers.Length; i++)
            {
                _blockers[count] = _cityObstacles[i];
                count++;
            }

            // The plates the marker layer really placed (any side of the marker), not only the estimate above.
            if (_markers != null)
            {
                var plates = _markers.CopyLabelRects(width, height, _plates);
                for (var i = 0; i < plates && count < _blockers.Length; i++)
                {
                    _blockers[count] = _plates[i];
                    count++;
                }
            }

            // The transport button (and its list while open) sits inside the map, bottom left.
            // The shell's own answer: it lays the control out above the tab bar, not on the bare safe area.
            if (_shell != null && count + 2 <= _blockers.Length
                && _shell.TryTransportScreenRects(width, height, out var button, out var list))
            {
                _blockers[count] = button;
                count++;
                if (list.width > 0f)
                {
                    _blockers[count] = list;
                    count++;
                }
            }

            // The floating tab bar: no sea name under it (visual identity step 6).
            if (_shell != null && count < _blockers.Length && _shell.TryTabBarScreenRect(width, height, out var bar))
            {
                _blockers[count] = bar;
                count++;
            }

            if (_shell != null && count < _blockers.Length && _shell.TryStatusScreenRect(width, height, out var chip))
            {
                _blockers[count] = chip;
                count++;
            }

            // The open road event chip (owner, 20 Dec): no sea name under it.
            if (count < _blockers.Length && MapRoadEventChip.TryCovered(gameObject.scene, center, size, width, height, out var covered))
            {
                _blockers[count] = covered;
                count++;
            }

            count = MapPanelCover.Collect(gameObject.scene, width, height, _blockers, count);
            count = MapRoadMomentBubble.Collect(gameObject.scene, width, height, _blockers, count);

            if (_events != null)
            {
                for (var i = 0; i < _events.ShownCount && count < _blockers.Length; i++)
                {
                    if (!_events.VisibleAt(i))
                        continue;
                    var position = _events.MiddleAt(i);
                    var at = MapMarkerLod.ToScreen(new Vector2(position.x, position.y), center, units, width, height);
                    var pixels = _events.PixelsAt(i);
                    _blockers[count] = EventRect(at, pixels);
                    count++;
                }
            }

            return count;
        }

        /// <summary>The screen rectangle a road-event icon of <paramref name="pixels"/> covers, padded.</summary>
        public static Rect EventRect(Vector2 screen, float pixels)
        {
            var half = pixels * 0.5f + EventPad;
            return new Rect(screen.x - half, screen.y - half, half * 2f, half * 2f);
        }

        /// <summary>Half the vehicle icon riding a route line, plus a margin, in screen pixels.</summary>
        public static float RoutePad(float screenHeight)
        {
            var height = screenHeight < 1f ? 1f : screenHeight;
            return MapRouteLayer.VehiclePixels * height / 1080f * 0.5f + 4f;
        }

        /// <summary>
        /// The lines names avoid, in screen pixels: first the grey road pieces in view (only while the road network
        /// shows; projected again only when the camera or screen changed), then delivery routes and the preview.
        /// </summary>
        MapWaterLabels.Lines CollectLines(Vector2 center, float size, float units, int width, int height)
        {
            var lines = new MapWaterLabels.Lines
            {
                Points = _lineScreen,
                Start = _lineStart,
                Length = _lineLength,
                Bounds = _lineBounds,
                StateRoad = _lineStateRoad,
                Count = 0,
                Pad = RoutePad(height)
            };

            // The pad follows the height, so the pose (centre, scale, screen) decides the road pieces fully.
            if (_roadUnits != units || _roadCenter != center || _roadWidth != width || _roadHeight != height)
            {
                _roadUnits = units;
                _roadCenter = center;
                _roadWidth = width;
                _roadHeight = height;
                lines.Count = 0;
                if (_roads != null && MapWaterRoadLines.Shows(size, width / (float)height))
                    _roads.Append(center, units, width, height, ref lines, LineSlots * MapRouteMesh.MaxPoints);
                _roadCount = lines.Count;
            }

            lines.Count = _roadCount;

            if (_routes != null)
            {
                for (var slot = 0; slot < MapRouteLayer.MaxRoutes; slot++)
                {
                    var key = _routes.SlotKey(slot);
                    var points = string.IsNullOrEmpty(key) ? 0 : _routes.SlotPointCount(slot);
                    if (!ReferenceEquals(_lineKey[slot], key) || _lineCount[slot] != points)
                    {
                        _lineKey[slot] = key;
                        _lineCount[slot] = points;
                        var offset = slot * MapRouteMesh.MaxPoints;
                        for (var p = 0; p < points && p < MapRouteMesh.MaxPoints; p++)
                            _lineWorld[offset + p] = _routes.SlotPoint(slot, p);
                    }
                }
            }
            else
            {
                for (var slot = 0; slot < MapRouteLayer.MaxRoutes; slot++)
                    _lineCount[slot] = 0;
            }

            if (_previewVersion != MapRoutePreview.Version)
            {
                _previewVersion = MapRoutePreview.Version;
                for (var option = 0; option < MapRoutePreview.MaxOptions; option++)
                {
                    var slot = MapRouteLayer.MaxRoutes + option;
                    var count = 0;
                    if (option < MapRoutePreview.Count)
                    {
                        var route = MapRoutePreview.Route(option);
                        if (route.HasEdges)
                            count = MapRoadNetwork.AssembleWorldRoute(route.NodeIds, route.EdgeIds, _previewPoints);
                        var offset = slot * MapRouteMesh.MaxPoints;
                        for (var p = 0; p < count && p < MapRouteMesh.MaxPoints; p++)
                            _lineWorld[offset + p] = _previewPoints[p];
                    }

                    _lineCount[slot] = count;
                }
            }

            var used = _roadCount;
            for (var slot = 0; slot < LineSlots; slot++)
            {
                var points = _lineCount[slot];
                if (points < 1)
                    continue;

                var offset = slot * MapRouteMesh.MaxPoints;
                var minX = float.MaxValue;
                var minY = float.MaxValue;
                var maxX = float.MinValue;
                var maxY = float.MinValue;
                for (var p = 0; p < points && p < MapRouteMesh.MaxPoints; p++)
                {
                    var at = MapMarkerLod.ToScreen(_lineWorld[offset + p], center, units, width, height);
                    _lineScreen[offset + p] = at;
                    if (at.x < minX)
                        minX = at.x;
                    if (at.y < minY)
                        minY = at.y;
                    if (at.x > maxX)
                        maxX = at.x;
                    if (at.y > maxY)
                        maxY = at.y;
                }

                _lineStart[used] = offset;
                _lineLength[used] = points < MapRouteMesh.MaxPoints ? points : MapRouteMesh.MaxPoints;
                _lineBounds[used] = new Rect(minX, minY, maxX - minX, maxY - minY);
                _lineStateRoad[used] = false;
                used++;
            }

            lines.Count = used;
            return lines;
        }

        Vector2[] _previewPoints;

        void FindSceneParts()
        {
            _searchedFrame = Time.frameCount;
            if (_searches < int.MaxValue)
                _searches++;
            var scene = gameObject.scene;
            if (!scene.IsValid())
                return;

            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                if (_rig == null)
                {
                    _rig = roots[i].GetComponentInChildren<MapCameraRig>(true);
                    if (_rig != null)
                        _camera = _rig.GetComponent<Camera>();
                }

                if (_markers == null)
                    _markers = roots[i].GetComponentInChildren<MapMarkerLayer>(true);
                if (_routes == null)
                    _routes = roots[i].GetComponentInChildren<MapRouteLayer>(true);
                if (_events == null)
                    _events = roots[i].GetComponentInChildren<MapRoadEventLayer>(true);
            }

            if (_shell == null && _canvas != null)
                _shell = _canvas.GetComponentInChildren<MapCommandShell>(true);
            if (_countries == null && _canvas != null)
                _countries = _canvas.GetComponentInChildren<MapCountryLabelLayer>(true);
        }

        void Build()
        {
            if (_built)
                return;

            _canvas = GetComponentInParent<Canvas>();
            _root = transform as RectTransform;
            if (_root == null)
                return;

            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            _root.offsetMin = Vector2.zero;
            _root.offsetMax = Vector2.zero;
            _root.pivot = new Vector2(0.5f, 0.5f);

            var waters = MapWaterCatalog.All;
            _world = new Vector2[waters.Length];
            _screen = new Vector2[waters.Length];
            _from = new Vector2[waters.Length * MapWaterLabels.PlaceSlots];
            _to = new Vector2[waters.Length * MapWaterLabels.PlaceSlots];
            _measured = new float[waters.Length];
            _names = new string[waters.Length];
            _fonts = new int[waters.Length];
            for (var i = 0; i < waters.Length; i++)
            {
                if (!MapProjection.TryProject(waters[i].Latitude, waters[i].Longitude, out _world[i]))
                    _world[i] = new Vector2(float.NaN, float.NaN);
            }

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var measureObject = new GameObject("WaterMeasure", typeof(RectTransform));
            measureObject.hideFlags = HideFlags.DontSave;
            measureObject.transform.SetParent(_root, false);
            _measure = measureObject.AddComponent<Text>();
            _measure.font = font;
            _measure.fontStyle = FontStyle.Italic;
            _measure.raycastTarget = false;
            _measure.color = new Color(0f, 0f, 0f, 0f);
            measureObject.SetActive(false);
            _texts = new Text[MapWaterLabels.Capacity];
            _tracks = new MapTrackedText[MapWaterLabels.Capacity];
            _slotWater = new int[MapWaterLabels.Capacity];
            _slotFont = new int[MapWaterLabels.Capacity];
            _chosen = new int[MapWaterLabels.Capacity];
            _occupied = new Rect[MapWaterLabels.Capacity];
            _countryPlaced = new MapCountryLabelLayer.Placed[MapCountryLabels.Capacity];
            _cityObstacles = new Rect[MapCities.All.Length * 2];
            _cityTogether = new bool[MapCities.All.Length * MapCities.All.Length];
            _cityParent = new int[MapCities.All.Length];
            _plates = new Rect[MapCities.All.Length];
            _blockers = new Rect[MapCountryLabels.Capacity + _cityObstacles.Length + _plates.Length + 5 + MapPanelCover.Max + MapRoadMomentBubble.Max + MapRoadEventLayer.MaxIcons];
            // Route slots first in the point buffer, then the road pieces (entries: roads first, then routes).
            _roads = new MapWaterRoadLines();
            _lineWorld = new Vector2[LineSlots * MapRouteMesh.MaxPoints];
            _lineScreen = new Vector2[LineSlots * MapRouteMesh.MaxPoints + _roads.PointCount];
            _previewPoints = new Vector2[MapRouteMesh.MaxPoints];
            _lineStart = new int[LineSlots + _roads.PieceCount];
            _lineLength = new int[LineSlots + _roads.PieceCount];
            _lineCount = new int[LineSlots];
            _lineKey = new string[LineSlots];
            _lineBounds = new Rect[LineSlots + _roads.PieceCount];
            _lineStateRoad = new bool[LineSlots + _roads.PieceCount];
            var ink = new Color(0.60f, 0.74f, 0.82f, 0.90f);
            for (var i = 0; i < _texts.Length; i++)
            {
                _slotWater[i] = -1;
                var item = new GameObject("WaterName", typeof(RectTransform));
                item.hideFlags = HideFlags.DontSave;
                item.transform.SetParent(_root, false);
                var rect = item.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                var text = item.AddComponent<Text>();
                text.font = font;
                text.fontStyle = FontStyle.Italic;
                text.alignment = TextAnchor.MiddleCenter;
                text.color = ink;
                text.horizontalOverflow = HorizontalWrapMode.Overflow;
                text.verticalOverflow = VerticalWrapMode.Overflow;
                text.raycastTarget = false;
                text.supportRichText = false;
                // The spacing runs before the shadow so the shadow copies the spaced glyphs.
                _tracks[i] = item.AddComponent<MapTrackedText>();
                var shadow = item.AddComponent<Shadow>();
                shadow.effectColor = new Color(0.02f, 0.05f, 0.08f, 0.55f);
                shadow.effectDistance = new Vector2(1f, -1f);
                shadow.useGraphicAlpha = true;
                item.SetActive(false);
                _texts[i] = text;
            }

            _built = true;
        }

        void EnsureNames(string language, int fontSize, float canvasScale)
        {
            if (_measure == null || _measured == null || _names == null)
                return;
            if (_measuredFont == fontSize && _measuredLocale == language && Mathf.Abs(_measuredScale - canvasScale) < 0.02f)
                return;

            _measure.gameObject.SetActive(true);
            var waters = MapWaterCatalog.All;
            for (var i = 0; i < waters.Length; i++)
            {
                var entryFont = MapWaterLabels.FontSize(fontSize, waters[i].Size);
                _fonts[i] = entryFont;
                _measure.fontSize = entryFont;
                var name = MapWaterLabels.Name(waters[i], language);
                _names[i] = name;
                _measure.text = name;
                if (_measure.font != null && !string.IsNullOrEmpty(name))
                    _measure.font.RequestCharactersInTexture(name, entryFont, _measure.fontStyle);
                var width = _measure.preferredWidth * canvasScale + MapWaterLabels.LabelPad;
                if (width < 8f)
                    width = MapWaterLabels.Width(name, entryFont * canvasScale * MapWaterLabels.GlyphFactor);
                _measured[i] = width;
            }

            _measure.text = string.Empty;
            _measure.gameObject.SetActive(false);
            _measuredFont = fontSize;
            _measuredScale = canvasScale;
            _measuredLocale = language;
        }

        void HideAll()
        {
            if (_texts == null)
                return;

            for (var i = 0; i < _texts.Length; i++)
            {
                if (_texts[i] != null && _texts[i].gameObject.activeSelf)
                    _texts[i].gameObject.SetActive(false);
                if (_slotWater != null)
                    _slotWater[i] = -1;
            }
        }
    }
}
