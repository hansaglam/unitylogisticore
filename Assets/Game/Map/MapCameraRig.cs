using System;
using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Map
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class MapCameraRig : MonoBehaviour
    {
        public const float CameraZ = -10f;

        /// <summary>Ease-in-out region flight. Long enough to read, short enough to stay direct.</summary>
        public const float RegionTransitionSeconds = 0.48f;

        Camera _camera;
        Vector2 _worldMin;
        Vector2 _worldMax;
        Vector2 _turkeyMin;
        Vector2 _turkeyMax;
        Vector2 _targetCenter;
        float _targetSize;
        Vector2 _moveFrom;
        float _moveFromSize;
        float _moveElapsed;
        MapScope _scope = MapScope.Turkey;
        bool _moving;
        bool _userAdjusted;
        bool _framed;
        float _appliedAspect;
        int _appliedWidth;
        int _appliedHeight;
        Rect _appliedSafe;
        bool _keepCity;
        Vector2 _keptCity;
        Rect _keptWindow;

        /// <summary>The slide that brings a selected city out from under the panel, and back, takes this long.</summary>
        public const float CitySlideSeconds = 0.30f;
        float _moveSeconds = RegionTransitionSeconds;

        public MapScope Scope => _scope;
        public bool UserAdjusted => _userAdjusted;
        public float TargetOrthographicSize => _targetSize;
        public Vector2 TargetCenter => _targetCenter;

        public event Action ScopeChanged;

        void Awake()
        {
            _camera = GetComponent<Camera>();
            CacheBounds();
        }

        void OnEnable()
        {
            if (_camera == null)
                _camera = GetComponent<Camera>();

            CacheBounds();
            if (!_framed && Application.isPlaying)
                ApplyImmediate(MapScope.Turkey);
        }

        void LateUpdate()
        {
            if (_camera == null)
                return;

            var aspect = Aspect();
            var safe = Screen.safeArea;
            var turkeyScreenChanged = _scope == MapScope.Turkey
                && (Screen.width != _appliedWidth || Screen.height != _appliedHeight || safe != _appliedSafe);
            if (!_userAdjusted && (Mathf.Abs(aspect - _appliedAspect) > 0.01f || turkeyScreenChanged))
                ApplyImmediate(_scope);
            else if (_userAdjusted && _scope == MapScope.Turkey && Mathf.Abs(aspect - _appliedAspect) > 0.01f)
                KeepInPlayArea(aspect);

            if (!_moving)
                return;

            _moveElapsed += Time.unscaledDeltaTime;
            var t = _moveSeconds <= 0f ? 1f : Mathf.Clamp01(_moveElapsed / _moveSeconds);
            SampleRegionTransition(_moveFrom, _moveFromSize, _targetCenter, _targetSize, t, out var next, out var nextSize);
            if (t >= 1f)
            {
                next = _targetCenter;
                nextSize = _targetSize;
                _moving = false;
            }

            transform.position = new Vector3(next.x, next.y, CameraZ);
            _camera.orthographicSize = nextSize;
        }

        /// <summary>
        /// The player's own view after the screen changed shape (a rotation, a resize): it keeps its zoom and centre
        /// where it can and moves the least it needs to stay inside the play area.
        /// </summary>
        void KeepInPlayArea(float aspect)
        {
            _appliedAspect = aspect;
            var size = MapViewMath.ClampSize(_camera.orthographicSize, MapFrames.MinimumOrthographicSize(aspect), MaxSize(_scope, aspect));
            var center = MapPlayArea.Clamp(new Vector2(transform.position.x, transform.position.y), size, aspect);
            _targetCenter = center;
            _targetSize = size;
            _moving = false;
            transform.position = new Vector3(center.x, center.y, CameraZ);
            _camera.orthographicSize = size;
        }

        public static float RegionTransitionEase(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        public static void SampleRegionTransition(
            Vector2 fromCenter,
            float fromSize,
            Vector2 toCenter,
            float toSize,
            float t,
            out Vector2 center,
            out float size)
        {
            var eased = RegionTransitionEase(t);
            center = Vector2.Lerp(fromCenter, toCenter, eased);
            size = Mathf.Lerp(fromSize, toSize, eased);
        }

        public void FocusWorld()
        {
            _userAdjusted = false;
            _moveSeconds = RegionTransitionSeconds;
            ApplyFocus(MapScope.World, smooth: true);
        }

        public void FocusTurkey()
        {
            _userAdjusted = false;
            _moveSeconds = RegionTransitionSeconds;
            ApplyFocus(MapScope.Turkey, smooth: true);
        }

        public void FocusRegion(MapScope scope)
        {
            if (scope == MapScope.World)
            {
                FocusWorld();
                return;
            }

            if (scope == MapScope.Turkey)
            {
                FocusTurkey();
                return;
            }

            _userAdjusted = false;
            _moveSeconds = RegionTransitionSeconds;
            ApplyFocus(scope, smooth: true);
        }

        public void Restore()
        {
            _userAdjusted = false;
            _moveSeconds = RegionTransitionSeconds;
            ApplyFocus(_scope, smooth: true);
        }

        public void ZoomIn()
        {
            ZoomAtScreen(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), 1.25f);
        }

        public void ZoomOut()
        {
            ZoomAtScreen(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), 0.8f);
        }

        public void ZoomAtScreen(Vector2 screen, float zoomInFactor)
        {
            if (_camera == null)
                return;

            ZoomStep(
                _scope,
                new Vector2(transform.position.x, transform.position.y),
                _camera.orthographicSize,
                screen,
                zoomInFactor,
                Aspect(),
                Screen.width,
                Screen.height,
                Screen.safeArea,
                _worldMin,
                _worldMax,
                out var newCenter,
                out var newSize);

            _userAdjusted = true;
            LastPlayerMove = Time.unscaledTime;
            _targetCenter = newCenter;
            _targetSize = newSize;
            _moving = false;
            transform.position = new Vector3(newCenter.x, newCenter.y, CameraZ);
            _camera.orthographicSize = newSize;
        }

        /// <summary>
        /// One zoom about <paramref name="screen"/> (pure; <see cref="ZoomAtScreen"/> applies it). Around Türkiye
        /// (owner, 21 Dec) a zoom-out slows down near the play area's farthest view and rests there, and the view
        /// stays inside the play area; elsewhere it is the world's limits, as before.
        /// </summary>
        public static void ZoomStep(
            MapScope scope,
            Vector2 center,
            float size,
            Vector2 screen,
            float zoomInFactor,
            float aspect,
            float screenWidth,
            float screenHeight,
            Rect safeArea,
            Vector2 worldMin,
            Vector2 worldMax,
            out Vector2 newCenter,
            out float newSize)
        {
            var farthest = MaxSize(scope, aspect);
            if (scope == MapScope.Turkey && zoomInFactor > 0.01f && zoomInFactor < 1f)
            {
                var wanted = MapPlayArea.SoftZoomOut(size, size / zoomInFactor, farthest);
                if (wanted > 0.0001f)
                    zoomInFactor = size / wanted;
            }

            TravelFor(scope, size, screenWidth, screenHeight, safeArea, worldMin, worldMax, out var travelMin, out var travelMax);
            MapViewMath.ZoomAbout(
                center,
                size,
                screen,
                zoomInFactor,
                aspect,
                screenWidth,
                screenHeight,
                MapFrames.MinimumOrthographicSize(aspect),
                farthest,
                travelMin,
                travelMax,
                out newCenter,
                out newSize);
        }

        public void PanScreenDelta(Vector2 screenDelta)
        {
            if (_camera == null)
                return;

            var center = PanStep(
                _scope,
                new Vector2(transform.position.x, transform.position.y),
                screenDelta,
                _camera.orthographicSize,
                Aspect(),
                Screen.width,
                Screen.height,
                Screen.safeArea,
                _worldMin,
                _worldMax);
            transform.position = new Vector3(center.x, center.y, CameraZ);
            _targetCenter = center;
            _targetSize = _camera.orthographicSize;
            _moving = false;
            _userAdjusted = true;
            LastPlayerMove = Time.unscaledTime;
        }

        /// <summary>
        /// The centre after one pan of <paramref name="screenDelta"/> pixels (pure; <see cref="PanScreenDelta"/>
        /// applies it). Around Türkiye (owner, 21 Dec) it eases into the play area's edge and rests there
        /// (<see cref="MapPlayArea.SoftPan"/>); elsewhere it stops at the world's limits, as before.
        /// </summary>
        public static Vector2 PanStep(
            MapScope scope,
            Vector2 center,
            Vector2 screenDelta,
            float size,
            float aspect,
            float screenWidth,
            float screenHeight,
            Rect safeArea,
            Vector2 worldMin,
            Vector2 worldMax)
        {
            var height = screenHeight < 1f ? 1f : screenHeight;
            var unitsPerPixel = (size * 2f) / height;
            var wanted = new Vector2(center.x - screenDelta.x * unitsPerPixel, center.y - screenDelta.y * unitsPerPixel);
            TravelFor(scope, size, screenWidth, screenHeight, safeArea, worldMin, worldMax, out var travelMin, out var travelMax);
            return scope == MapScope.Turkey
                ? MapPlayArea.SoftPan(center, wanted, size, aspect, travelMin, travelMax)
                : MapViewMath.ClampCenter(wanted, size, aspect, travelMin, travelMax);
        }

        /// <summary>
        /// Centres <paramref name="world"/> ("show on map"). Around Türkiye the play area leaves the opening view
        /// almost no room to move, so the view zooms in just enough to centre the point inside it
        /// (<see cref="MapPlayArea.FocusSize"/>), never past the closest zoom; elsewhere the zoom is kept, as before.
        /// </summary>
        public void FocusWorldPoint(Vector2 world)
        {
            if (_camera == null)
                return;

            FocusStep(
                _scope,
                world,
                _camera.orthographicSize,
                Aspect(),
                Screen.width,
                Screen.height,
                Screen.safeArea,
                _worldMin,
                _worldMax,
                out var center,
                out var size);
            transform.position = new Vector3(center.x, center.y, CameraZ);
            _camera.orthographicSize = size;
            _targetCenter = center;
            _targetSize = size;
            _moving = false;
            _userAdjusted = true;
        }

        /// <summary>
        /// Akış-2 (2): shows the first <paramref name="count"/> of <paramref name="points"/> (the headquarters
        /// choice: the city and its two free neighbours) inside <paramref name="window"/> (screen pixels: the map
        /// left of the panel), sliding there. Returns false when the zoom limits leave one of them outside.
        /// <paramref name="close"/>: as near as they fit, not at the player's zoom (a pack's new cities).
        /// </summary>
        public bool FramePoints(Vector2[] points, int count, Rect window, bool close = false)
        {
            if (_camera == null || points == null || count <= 0)
                return false;

            Vector2 center;
            float newSize;
            var shown = close
                ? FrameClose(_scope, points, count, Aspect(), Screen.width, Screen.height, Screen.safeArea, window, _worldMin, _worldMax, out center, out newSize)
                : FrameStep(_scope, points, count, _moving ? _targetSize : _camera.orthographicSize, Aspect(), Screen.width, Screen.height, Screen.safeArea, window, _worldMin, _worldMax, out center, out newSize);
            _targetCenter = center;
            _targetSize = newSize;
            _userAdjusted = true;
            SlideTo(CitySlideSeconds);
            return shown;
        }

        bool _revealed;
        Vector2 _revealCenter;
        float _revealSize;

        /// <summary>Unscaled time of the player's last pan or zoom.</summary>
        public float LastPlayerMove { get; private set; } = -100f;

        /// <summary>
        /// Brings the first <paramref name="count"/> of <paramref name="points"/> out from under a strip into
        /// <paramref name="window"/> (screen pixels) by the least slide; closer only when the travel limits leave no
        /// room to slide. Nothing moves when they are already there. A framed view goes back with
        /// <see cref="EndReveal"/>.
        /// </summary>
        public bool Reveal(Vector2[] points, int count, Rect window)
        {
            if (_camera == null || points == null || count <= 0)
                return false;

            var from = _moving ? _targetCenter : new Vector2(transform.position.x, transform.position.y);
            var size = _moving ? _targetSize : _camera.orthographicSize;
            var shown = RevealStep(_scope, points, count, from, size, Aspect(), Screen.width, Screen.height, Screen.safeArea, window, _worldMin, _worldMax, out var center, out var newSize);
            if (!shown || ((center - from).sqrMagnitude < 0.0000001f && Mathf.Approximately(size, newSize)))
                return shown;

            _revealed = !_userAdjusted || (_revealed && AtReveal());
            _targetCenter = _revealCenter = center;
            _targetSize = _revealSize = newSize;
            _userAdjusted = true;
            SlideTo(CitySlideSeconds);
            return true;
        }

        /// <summary>
        /// As <see cref="Reveal"/>, into whichever of the first <paramref name="windowCount"/> of
        /// <paramref name="windows"/> takes the least move (<see cref="RevealAnyStep"/>): the map a card leaves free
        /// can lie on more than one side of it (owner, 28 Dec: the first-run guide). False, and nothing moves, when no
        /// window can show them.
        /// </summary>
        public bool RevealInAny(Vector2[] points, int count, Rect[] windows, int windowCount)
        {
            if (_camera == null || points == null || count <= 0 || windows == null)
                return false;

            var from = _moving ? _targetCenter : new Vector2(transform.position.x, transform.position.y);
            var size = _moving ? _targetSize : _camera.orthographicSize;
            var best = RevealAnyStep(_scope, points, count, from, size, Aspect(), Screen.width, Screen.height, Screen.safeArea, windows, windowCount, _worldMin, _worldMax, out _, out _);
            return best >= 0 && Reveal(points, count, windows[best]);
        }

        /// <summary>
        /// The window <see cref="RevealInAny"/> uses (pure): of those where <see cref="RevealStep"/> shows the points,
        /// one that keeps the zoom before one that does not, then the shortest slide. Returns its index and the view,
        /// or -1 and the same view when none can show them.
        /// </summary>
        public static int RevealAnyStep(
            MapScope scope,
            Vector2[] points,
            int count,
            Vector2 center,
            float size,
            float aspect,
            float screenWidth,
            float screenHeight,
            Rect safeArea,
            Rect[] windows,
            int windowCount,
            Vector2 worldMin,
            Vector2 worldMax,
            out Vector2 newCenter,
            out float newSize)
        {
            newCenter = center;
            newSize = size;
            var best = -1;
            var bestZooms = true;
            var bestSlide = float.MaxValue;
            for (var i = 0; windows != null && i < windowCount && i < windows.Length; i++)
            {
                var window = windows[i];
                if (window.width < 1f || window.height < 1f)
                    continue;
                if (!RevealStep(scope, points, count, center, size, aspect, screenWidth, screenHeight, safeArea, window, worldMin, worldMax, out var to, out var zoom))
                    continue;
                var zooms = !Mathf.Approximately(zoom, size);
                var slide = (to - center).sqrMagnitude;
                if (best >= 0 && ((zooms && !bestZooms) || (zooms == bestZooms && slide >= bestSlide)))
                    continue;
                best = i;
                bestZooms = zooms;
                bestSlide = slide;
                newCenter = to;
                newSize = zoom;
            }

            return best;
        }

        /// <summary>What was revealed is gone: a framed view slides back; a view the player has moved since stays.</summary>
        public void EndReveal()
        {
            var back = _revealed && AtReveal();
            _revealed = false;
            if (!back || _camera == null)
                return;
            _userAdjusted = false;
            _moveSeconds = CitySlideSeconds;
            ApplyFocus(_scope, smooth: true);
        }

        bool AtReveal()
        {
            return _userAdjusted && _targetCenter == _revealCenter && Mathf.Approximately(_targetSize, _revealSize);
        }

        /// <summary>The view after <see cref="Reveal"/> (pure). False, and the same view, when no view shows them all.</summary>
        public static bool RevealStep(
            MapScope scope,
            Vector2[] points,
            int count,
            Vector2 center,
            float size,
            float aspect,
            float screenWidth,
            float screenHeight,
            Rect safeArea,
            Rect window,
            Vector2 worldMin,
            Vector2 worldMax,
            out Vector2 newCenter,
            out float newSize)
        {
            newCenter = center;
            newSize = size;
            if (points == null || count <= 0 || AllInside(points, count, center, size, screenWidth, screenHeight, window))
                return true;
            // A pixel of slack: the slide ends exactly on the window's edge.
            var slack = Rect.MinMaxRect(window.xMin - 1f, window.yMin - 1f, window.xMax + 1f, window.yMax + 1f);
            var closest = MapFrames.MinimumOrthographicSize(aspect);
            for (var step = 0; step < 40; step++)
            {
                newCenter = center;
                for (var i = 0; i < count; i++)
                    newCenter = CenterKeeping(points[i], newCenter, newSize, screenWidth, screenHeight, window);
                TravelFor(scope, newSize, screenWidth, screenHeight, safeArea, worldMin, worldMax, out var travelMin, out var travelMax);
                newCenter = MapViewMath.ClampCenter(newCenter, newSize, aspect, travelMin, travelMax);
                if (AllInside(points, count, newCenter, newSize, screenWidth, screenHeight, slack))
                    return true;
                if (newSize <= closest + 0.0001f)
                    break;
                // The travel limits stopped the slide: a slightly nearer view has more room.
                newSize = Mathf.Max(closest, newSize * 0.96f);
            }

            newCenter = center;
            newSize = size;
            return false;
        }

        /// <summary>
        /// The view after <see cref="FramePoints"/> (pure): the points' middle at the middle of
        /// <paramref name="window"/>, keeping the zoom when they fit there, else zooming in to the size that fits
        /// them and, when the travel limits push one out, closer still (never past the closest zoom nor beyond the
        /// farthest). True when every point lands inside the window.
        /// </summary>
        public static bool FrameStep(
            MapScope scope,
            Vector2[] points,
            int count,
            float size,
            float aspect,
            float screenWidth,
            float screenHeight,
            Rect safeArea,
            Rect window,
            Vector2 worldMin,
            Vector2 worldMax,
            out Vector2 newCenter,
            out float newSize)
        {
            if (aspect < 0.05f)
                aspect = 1f;
            count = points == null ? 0 : Mathf.Min(count, points.Length);
            newCenter = Vector2.zero;
            newSize = size;
            if (count <= 0 || screenWidth < 1f || screenHeight < 1f || window.width < 1f || window.height < 1f)
                return false;

            var min = points[0];
            var max = points[0];
            for (var i = 1; i < count; i++)
            {
                min = Vector2.Min(min, points[i]);
                max = Vector2.Max(max, points[i]);
            }

            var closest = MapFrames.MinimumOrthographicSize(aspect);
            var farthest = Mathf.Max(closest, MaxSize(scope, aspect));
            MapViewMath.FitInViewport(min, max, aspect, 1f, window, screenWidth, screenHeight, out _, out var fit);
            var needed = Mathf.Clamp(fit, closest, farthest);
            var current = Mathf.Clamp(size, closest, farthest);
            // Keep the player's zoom when the three fit at it; otherwise the size that fits them.
            var trial = current >= needed ? current : needed;
            for (var step = 0; step < 24; step++)
            {
                newSize = trial;
                newCenter = FrameCenter(scope, min, max, trial, aspect, screenWidth, screenHeight, safeArea, window, worldMin, worldMax);
                if (AllInside(points, count, newCenter, trial, screenWidth, screenHeight, window))
                    return true;
                if (trial <= closest + 0.0001f)
                    break;
                // Closer: the travel limits leave a nearer view more room to bring the points over.
                trial = Mathf.Max(closest, trial > needed ? needed : trial * 0.85f);
            }

            return false;
        }

        /// <summary>
        /// The nearest view that shows every point inside <paramref name="window"/> (pure): from the size that fits them
        /// outwards, because the travel limits hold a near view back at the country's edge. Points too far apart for one
        /// view end at the farthest zoom (false).
        /// </summary>
        public static bool FrameClose(
            MapScope scope,
            Vector2[] points,
            int count,
            float aspect,
            float screenWidth,
            float screenHeight,
            Rect safeArea,
            Rect window,
            Vector2 worldMin,
            Vector2 worldMax,
            out Vector2 newCenter,
            out float newSize)
        {
            if (aspect < 0.05f)
                aspect = 1f;
            count = points == null ? 0 : Mathf.Min(count, points.Length);
            newCenter = Vector2.zero;
            newSize = Mathf.Max(MapFrames.MinimumOrthographicSize(aspect), MaxSize(scope, aspect));
            if (count <= 0 || screenWidth < 1f || screenHeight < 1f || window.width < 1f || window.height < 1f)
                return false;

            var min = points[0];
            var max = points[0];
            for (var i = 1; i < count; i++)
            {
                min = Vector2.Min(min, points[i]);
                max = Vector2.Max(max, points[i]);
            }

            var farthest = newSize;
            MapViewMath.FitInViewport(min, max, aspect, 1f, window, screenWidth, screenHeight, out _, out var fit);
            newSize = Mathf.Clamp(fit, MapFrames.MinimumOrthographicSize(aspect), farthest);
            while (true)
            {
                newCenter = FrameCenter(scope, min, max, newSize, aspect, screenWidth, screenHeight, safeArea, window, worldMin, worldMax);
                if (AllInside(points, count, newCenter, newSize, screenWidth, screenHeight, window))
                    return true;
                if (newSize >= farthest)
                    return false;
                newSize = Mathf.Min(farthest, newSize * 1.05f);
            }
        }

        static Vector2 FrameCenter(MapScope scope, Vector2 min, Vector2 max, float size, float aspect, float screenWidth, float screenHeight, Rect safeArea, Rect window, Vector2 worldMin, Vector2 worldMax)
        {
            var nx = window.center.x / screenWidth;
            var ny = window.center.y / screenHeight;
            var focus = (min + max) * 0.5f;
            var center = new Vector2(focus.x - (nx - 0.5f) * 2f * size * aspect, focus.y - (ny - 0.5f) * 2f * size);
            TravelFor(scope, size, screenWidth, screenHeight, safeArea, worldMin, worldMax, out var travelMin, out var travelMax);
            return MapViewMath.ClampCenter(center, size, aspect, travelMin, travelMax);
        }

        static bool AllInside(Vector2[] points, int count, Vector2 center, float size, float screenWidth, float screenHeight, Rect window)
        {
            var units = MapMarkerLod.UnitsPerPixel(size, screenHeight);
            for (var i = 0; i < count; i++)
            {
                if (!window.Contains(MapMarkerLod.ToScreen(points[i], center, units, screenWidth, screenHeight)))
                    return false;
            }

            return true;
        }

        /// <summary>The view after <see cref="FocusWorldPoint"/> (pure).</summary>
        public static void FocusStep(
            MapScope scope,
            Vector2 world,
            float size,
            float aspect,
            float screenWidth,
            float screenHeight,
            Rect safeArea,
            Vector2 worldMin,
            Vector2 worldMax,
            out Vector2 newCenter,
            out float newSize)
        {
            newSize = scope == MapScope.Turkey
                ? MapPlayArea.FocusSize(world, size, aspect, MapFrames.MinimumOrthographicSize(aspect))
                : size;
            TravelFor(scope, newSize, screenWidth, screenHeight, safeArea, worldMin, worldMax, out var travelMin, out var travelMax);
            newCenter = MapViewMath.ClampCenter(world, newSize, aspect, travelMin, travelMax);
        }

        public void ApplyImmediate(MapScope scope)
        {
            ApplyFocus(scope, smooth: false);
        }

        /// <summary>True while the camera keeps a selected city in the open part of the map.</summary>
        public bool KeepsCity => _keepCity;

        /// <summary>
        /// Visual identity step 6: keeps the city at <paramref name="world"/> inside <paramref name="window"/>
        /// (screen pixels: the map the open panel leaves free). The camera only slides, by the least it needs;
        /// it never zooms. The framed view (the player has not moved the map) takes the city into its frame; a
        /// view the player chose slides from where it is and keeps its zoom.
        /// </summary>
        public void KeepCityInView(Vector2 world, Rect window)
        {
            if (_camera == null)
                return;

            _keepCity = true;
            _keptCity = world;
            _keptWindow = window;
            if (!_userAdjusted)
            {
                _moveSeconds = CitySlideSeconds;
                ApplyFocus(_scope, smooth: true);
                return;
            }

            var size = _moving ? _targetSize : _camera.orthographicSize;
            var from = _moving ? _targetCenter : new Vector2(transform.position.x, transform.position.y);
            var center = CenterKeeping(world, from, size, Screen.width, Screen.height, window);
            Travel(_scope, size, out var travelMin, out var travelMax);
            center = MapViewMath.ClampCenter(center, size, Aspect(), travelMin, travelMax);
            if ((center - from).sqrMagnitude < 0.0000001f)
                return;

            _targetCenter = center;
            _targetSize = size;
            SlideTo(CitySlideSeconds);
        }

        /// <summary>The city's panel closed: a framed view slides back to its frame; the player's own view stays.</summary>
        public void ReleaseCity()
        {
            if (!_keepCity)
                return;

            _keepCity = false;
            if (_userAdjusted || _camera == null)
                return;

            _moveSeconds = CitySlideSeconds;
            ApplyFocus(_scope, smooth: true);
        }

        void SlideTo(float seconds)
        {
            if (!Application.isPlaying || seconds <= 0f)
            {
                transform.position = new Vector3(_targetCenter.x, _targetCenter.y, CameraZ);
                _camera.orthographicSize = _targetSize;
                _moving = false;
                return;
            }

            _moveSeconds = seconds;
            _moveFrom = new Vector2(transform.position.x, transform.position.y);
            _moveFromSize = _camera.orthographicSize;
            _moveElapsed = 0f;
            _moving = true;
        }

        /// <summary>
        /// The camera centre nearest to <paramref name="center"/> that shows <paramref name="world"/> inside
        /// <paramref name="window"/> (screen pixels) at orthographic <paramref name="size"/>: the same centre when
        /// the point is already there. Pure; the size is never changed.
        /// </summary>
        public static Vector2 CenterKeeping(Vector2 world, Vector2 center, float size, float screenWidth, float screenHeight, Rect window)
        {
            if (screenWidth < 1f || screenHeight < 1f || size < 0.0001f || window.width < 1f || window.height < 1f)
                return center;

            var units = MapMarkerLod.UnitsPerPixel(size, screenHeight);
            var screen = MapMarkerLod.ToScreen(world, center, units, screenWidth, screenHeight);
            if (screen.x > window.xMax)
                center.x += (screen.x - window.xMax) * units;
            else if (screen.x < window.xMin)
                center.x -= (window.xMin - screen.x) * units;
            if (screen.y > window.yMax)
                center.y += (screen.y - window.yMax) * units;
            else if (screen.y < window.yMin)
                center.y -= (window.yMin - screen.y) * units;
            return center;
        }

        /// <summary>
        /// Reapplies the current frame after the command shell changes the open area.
        /// A pan, a pinch, or a region flight already on its way leaves that view alone.
        /// </summary>
        public void ReframeForChrome()
        {
            if (_userAdjusted || _moving)
                return;

            ApplyImmediate(_scope);
        }

        /// <summary>
        /// Keeps the Türkiye zoom floor and moves the opening frame only enough for the
        /// eight city hit targets to land in the command shell's open map area.
        /// Geographic coordinates are not changed. The size never goes below the
        /// existing Türkiye fit, and it never goes past the world frame.
        /// </summary>
        public static void FitCitiesInside(
            Vector2 fittedCenter,
            float fittedSize,
            float aspect,
            float screenWidth,
            float screenHeight,
            Rect safeArea,
            Vector2 worldMin,
            Vector2 worldMax,
            out Vector2 center,
            out float size)
        {
            center = fittedCenter;
            size = fittedSize;
            if (screenWidth < 1f || screenHeight < 1f || fittedSize < 0.0001f)
                return;

            var hole = Inset(MapCommandLayout.CameraHole(screenWidth, screenHeight, safeArea), MapMarkerLod.MarkerHitPixels + CityClearancePixels);
            if (hole.width < 24f || hole.height < 24f)
                return;

            var maxSize = MapFrames.MaximumOrthographicSize(aspect);
            for (var step = 0; step < 32; step++)
            {
                var fit = ShiftInto(ref center, size, hole, screenWidth, screenHeight);
                if (fit == CityFit.Inside)
                    break;
                if (fit == CityFit.Shifted)
                    continue;
                if (size >= maxSize - 0.001f)
                    break;

                size = Mathf.Min(maxSize, size * 1.05f);
            }

            // The glass panel (visual identity step 5) is wider than the room the frame keeps for it. Where a
            // shift alone can do it, the framing cities' touch targets also stay clear of the open panel (that
            // edge has no extra clearance, so the frame moves the least it needs). The frame never zooms out for
            // it: on a screen too narrow for both, the map stays as it was and the map step decides how the camera
            // follows the panel.
            var open = MapCommandLayout.Evaluate(screenWidth, screenHeight, safeArea, true);
            var panelEdge = open.ContextOpen ? open.Viewport.xMax - MapMarkerLod.MarkerHitPixels - 1f : hole.xMax;
            if (panelEdge < hole.xMax)
            {
                var beside = new Rect(hole.xMin, hole.yMin, panelEdge - hole.xMin, hole.height);
                var moved = center;
                for (var step = 0; step < 4 && beside.width >= 24f; step++)
                {
                    var fit = ShiftInto(ref moved, size, beside, screenWidth, screenHeight);
                    if (fit == CityFit.Shifted)
                        continue;
                    if (fit == CityFit.Inside)
                        center = moved;
                    break;
                }
            }

            center = MapViewMath.ClampCenter(center, size, aspect, worldMin, worldMax);
        }

        enum CityFit
        {
            Inside = 0,
            Shifted = 1,
            Overflow = 2
        }

        static CityFit ShiftInto(ref Vector2 center, float size, Rect hole, float screenWidth, float screenHeight)
        {
            var units = MapMarkerLod.UnitsPerPixel(size, screenHeight);
            var west = 0f;
            var east = 0f;
            var south = 0f;
            var north = 0f;
            var minX = float.MaxValue;
            var maxX = float.MinValue;
            var minY = float.MaxValue;
            var maxY = float.MinValue;
            var framing = MapCities.Framing;
            for (var i = 0; i < framing.Length; i++)
            {
                var city = framing[i];
                var world = MapProjection.Project(city.Latitude, city.Longitude);
                var screen = MapMarkerLod.ToScreen(world, center, units, screenWidth, screenHeight);
                minX = Mathf.Min(minX, screen.x);
                maxX = Mathf.Max(maxX, screen.x);
                minY = Mathf.Min(minY, screen.y);
                maxY = Mathf.Max(maxY, screen.y);
                if (screen.x < hole.xMin)
                    west = Mathf.Max(west, hole.xMin - screen.x);
                else if (screen.x > hole.xMax)
                    east = Mathf.Max(east, screen.x - hole.xMax);

                if (screen.y < hole.yMin)
                    south = Mathf.Max(south, hole.yMin - screen.y);
                else if (screen.y > hole.yMax)
                    north = Mathf.Max(north, screen.y - hole.yMax);
            }

            // The cities' spread wider (or taller) than the hole can't be fixed by a shift: a shift that clears
            // one edge would push the other edge out, and the next step would shift back (81 cities, İ2).
            var overflow = (west > 0.5f && east > 0.5f) || (south > 0.5f && north > 0.5f)
                || maxX - minX > hole.width + 0.5f || maxY - minY > hole.height + 0.5f;
            var shifted = false;
            if (west > 0.5f && east <= 0.5f)
            {
                center.x -= west * units;
                shifted = true;
            }
            else if (east > 0.5f && west <= 0.5f)
            {
                center.x += east * units;
                shifted = true;
            }

            if (south > 0.5f && north <= 0.5f)
            {
                center.y -= south * units;
                shifted = true;
            }
            else if (north > 0.5f && south <= 0.5f)
            {
                center.y += north * units;
                shifted = true;
            }

            if (overflow)
                return CityFit.Overflow;
            if (!shifted && west <= 0.5f && east <= 0.5f && south <= 0.5f && north <= 0.5f)
                return CityFit.Inside;
            return shifted ? CityFit.Shifted : CityFit.Overflow;
        }

        /// <summary>
        /// Frames a projected region in the map hole. Coverage frames reserve the
        /// right-hand panel when that still keeps the region in view, and use the
        /// wider closed hole only when it shows more of the geographic box.
        /// Contained frames use the closed hole, because choosing a region closes
        /// that panel before the camera moves.
        /// </summary>
        public static void FrameScope(
            MapScope scope,
            float aspect,
            float screenWidth,
            float screenHeight,
            Rect safeArea,
            Vector2 worldMin,
            Vector2 worldMax,
            out Vector2 center,
            out float orthographicSize)
        {
            if (!MapFrames.TryFrame(scope, out var boundsMin, out var boundsMax, out var mode))
            {
                MapViewMath.Fit(worldMin, worldMax, aspect, MapFrames.WorldFocusPadding, out center, out orthographicSize);
                return;
            }

            if (scope == MapScope.Oceania || scope == MapScope.NorthAmerica || scope == MapScope.SouthAmerica)
            {
                var hole = MapCommandLayout.Evaluate(screenWidth, screenHeight, safeArea, false).Viewport;
                MapViewMath.FitInViewport(
                    boundsMin,
                    boundsMax,
                    aspect,
                    MapFrames.RegionFocusPadding,
                    hole,
                    screenWidth,
                    screenHeight,
                    out _,
                    out var preview);
                PresentationTravel(
                    scope,
                    preview,
                    screenWidth,
                    screenHeight,
                    safeArea,
                    worldMin,
                    worldMax,
                    out worldMin,
                    out worldMax);
            }

            RegionFrame(
                boundsMin,
                boundsMax,
                aspect,
                screenWidth,
                screenHeight,
                safeArea,
                worldMin,
                worldMax,
                out center,
                out orthographicSize,
                mode);
        }

        public static void RegionFrame(
            Vector2 boundsMin,
            Vector2 boundsMax,
            float aspect,
            float screenWidth,
            float screenHeight,
            Rect safeArea,
            Vector2 worldMin,
            Vector2 worldMax,
            out Vector2 center,
            out float orthographicSize)
        {
            RegionFrame(
                boundsMin,
                boundsMax,
                aspect,
                screenWidth,
                screenHeight,
                safeArea,
                worldMin,
                worldMax,
                out center,
                out orthographicSize,
                MapFrames.RegionFrameMode.Coverage);
        }

        public static void RegionFrame(
            Vector2 boundsMin,
            Vector2 boundsMax,
            float aspect,
            float screenWidth,
            float screenHeight,
            Rect safeArea,
            Vector2 worldMin,
            Vector2 worldMax,
            out Vector2 center,
            out float orthographicSize,
            MapFrames.RegionFrameMode mode)
        {
            var closedLayout = MapCommandLayout.Evaluate(screenWidth, screenHeight, safeArea, false);
            var openViewport = MapCommandLayout.CameraHole(screenWidth, screenHeight, safeArea);
            SolveRegion(boundsMin, boundsMax, aspect, screenWidth, screenHeight, openViewport, worldMin, worldMax, mode, out var openCenter, out var openSize);
            SolveRegion(boundsMin, boundsMax, aspect, screenWidth, screenHeight, closedLayout.Viewport, worldMin, worldMax, mode, out var closedCenter, out var closedSize);
            // A region choice closes the context panel first. Contained frames,
            // and South America's closed coverage fit, use that wider hole.
            // Coverage frames stay on the open hole unless the closed hole
            // actually shows more of the geographic box.
            if (mode == MapFrames.RegionFrameMode.Contain
                || mode == MapFrames.RegionFrameMode.ClosedCoverage)
            {
                center = closedCenter;
                orthographicSize = closedSize;
                return;
            }

            var openCover = ViewportCoverage(boundsMin, boundsMax, openCenter, openSize, aspect, openViewport, screenWidth, screenHeight);
            var closedCover = ViewportCoverage(boundsMin, boundsMax, closedCenter, closedSize, aspect, closedLayout.Viewport, screenWidth, screenHeight);
            if (Mathf.Min(closedCover.x, closedCover.y) > Mathf.Min(openCover.x, openCover.y) + 0.01f)
            {
                center = closedCenter;
                orthographicSize = closedSize;
                return;
            }

            center = openCenter;
            orthographicSize = openSize;
        }

        public static Vector2 ViewportCoverage(
            Vector2 boundsMin,
            Vector2 boundsMax,
            Vector2 center,
            float orthographicSize,
            float aspect,
            Rect viewport,
            float screenWidth,
            float screenHeight)
        {
            return MapViewMath.ViewportSpan(
                boundsMin,
                boundsMax,
                center,
                orthographicSize,
                aspect,
                viewport,
                screenWidth,
                screenHeight);
        }

        static void SolveRegion(
            Vector2 boundsMin,
            Vector2 boundsMax,
            float aspect,
            float screenWidth,
            float screenHeight,
            Rect viewport,
            Vector2 worldMin,
            Vector2 worldMax,
            MapFrames.RegionFrameMode mode,
            out Vector2 center,
            out float size)
        {
            if (mode == MapFrames.RegionFrameMode.Width || mode == MapFrames.RegionFrameMode.Contain)
            {
                MapViewMath.FitInViewport(
                    boundsMin,
                    boundsMax,
                    aspect,
                    MapFrames.RegionFocusPadding,
                    viewport,
                    screenWidth,
                    screenHeight,
                    out center,
                    out size);
            }
            else
            {
                MapViewMath.FitClamped(
                    boundsMin,
                    boundsMax,
                    aspect,
                    MapFrames.RegionFocusPadding,
                    viewport,
                    screenWidth,
                    screenHeight,
                    MapFrames.MinimumOrthographicSize(aspect),
                    MapFrames.MaximumOrthographicSize(aspect),
                    worldMin,
                    worldMax,
                    out center,
                    out size);
            }

            size = MapViewMath.ClampSize(size, MapFrames.MinimumOrthographicSize(aspect), MapFrames.MaximumOrthographicSize(aspect));
            center = MapViewMath.ClampCenter(center, size, aspect, worldMin, worldMax);
        }

        static Rect Inset(Rect rect, float padding)
        {
            rect.xMin += padding;
            rect.yMin += padding;
            rect.xMax -= padding;
            rect.yMax -= padding;
            return rect;
        }

        void ApplyFocus(MapScope scope, bool smooth)
        {
            if (_camera == null)
                _camera = GetComponent<Camera>();

            CacheBounds();
            var aspect = Aspect();
            var boundsMin = scope == MapScope.World ? _worldMin : _turkeyMin;
            var boundsMax = scope == MapScope.World ? _worldMax : _turkeyMax;
            var padding = scope == MapScope.World ? MapFrames.WorldFocusPadding : MapFrames.TurkeyFocusPadding;
            Vector2 center;
            float size;
            if (scope == MapScope.World || scope == MapScope.Turkey)
            {
                MapViewMath.Fit(boundsMin, boundsMax, aspect, padding, out center, out size);
            }
            else if (MapFrames.TryFrame(scope, out boundsMin, out boundsMax, out _))
            {
                FrameScope(
                    scope,
                    aspect,
                    Screen.width,
                    Screen.height,
                    Screen.safeArea,
                    _worldMin,
                    _worldMax,
                    out center,
                    out size);
            }
            else
            {
                MapViewMath.Fit(_worldMin, _worldMax, aspect, MapFrames.WorldFocusPadding, out center, out size);
            }

            size = MapViewMath.ClampSize(size, MapFrames.MinimumOrthographicSize(aspect), MaxSize(scope, aspect));
            Travel(scope, size, out var travelMin, out var travelMax);
            center = MapViewMath.ClampCenter(center, size, aspect, travelMin, travelMax);
            if (scope == MapScope.Turkey)
            {
                // Owner, 21 Dec: the whole of Türkiye with a little room, clear of the top chips and the tab bar,
                // inside the play area.
                TurkeyOpening(aspect, Screen.width, Screen.height, Screen.safeArea, UiScale.Screen(Screen.height), out center, out size);
                Travel(scope, size, out travelMin, out travelMax);
            }

            // A selected city stays in the map the open panel leaves free: the frame slides for it, never zooms.
            if (_keepCity)
            {
                center = CenterKeeping(_keptCity, center, size, Screen.width, Screen.height, _keptWindow);
                center = MapViewMath.ClampCenter(center, size, aspect, travelMin, travelMax);
            }

            var changed = _scope != scope;
            _scope = scope;
            _targetCenter = center;
            _targetSize = size;
            _appliedAspect = aspect;
            _appliedWidth = Screen.width;
            _appliedHeight = Screen.height;
            _appliedSafe = Screen.safeArea;
            _framed = true;

            var live = new Vector2(transform.position.x, transform.position.y);
            var liveSize = _camera.orthographicSize;
            var arrived = (live - center).sqrMagnitude < 0.000001f && Mathf.Abs(liveSize - size) < 0.0001f;
            if (!smooth || !Application.isPlaying || arrived)
            {
                transform.position = new Vector3(center.x, center.y, CameraZ);
                _camera.orthographicSize = size;
                _moving = false;
            }
            else
            {
                _moveFrom = live;
                _moveFromSize = liveSize;
                _moveElapsed = 0f;
                _moving = true;
            }

            if (changed)
                ScopeChanged?.Invoke();
        }

        /// <summary>
        /// Travel limits for one preset. The mesh stays the world presentation.
        /// A region may cross that edge only by the chrome that already covers
        /// the screen: Oceania's right bleed, North America's rail, or South
        /// America's footer. The useful map hole stays on the mesh.
        /// </summary>
        public static void PresentationTravel(
            MapScope scope,
            float orthographicSize,
            float screenWidth,
            float screenHeight,
            Rect safeArea,
            Vector2 worldMin,
            Vector2 worldMax,
            out Vector2 travelMin,
            out Vector2 travelMax)
        {
            travelMin = worldMin;
            travelMax = worldMax;
            if (orthographicSize <= 0.0001f || screenHeight < 1f || screenWidth < 1f)
                return;

            var hole = MapCommandLayout.Evaluate(screenWidth, screenHeight, safeArea, false).Viewport;
            var units = orthographicSize * 2f / screenHeight;
            if (scope == MapScope.Oceania)
                travelMax.x += Mathf.Max(0f, screenWidth - hole.xMax) * units;
            else if (scope == MapScope.NorthAmerica)
                travelMin.x -= Mathf.Max(0f, hole.xMin) * units;
            else if (scope == MapScope.SouthAmerica)
                travelMin.y -= Mathf.Max(0f, hole.yMin) * units;
        }

        /// <summary>
        /// The opening Türkiye view (pure): Türkiye's extent with <see cref="MapPlayArea.OpeningMargin"/> fitted
        /// into the map the HUD leaves free (<see cref="MapPlayArea.FreeMap"/>: below the top chips, above the
        /// floating tab bar), at the play area's farthest zoom at most and inside the play area.
        /// <paramref name="point"/> is screen pixels per design point (<see cref="UiScale.Screen"/>).
        /// </summary>
        public static void TurkeyOpening(float aspect, float screenWidth, float screenHeight, Rect safeArea, float point, out Vector2 center, out float size)
        {
            var free = MapPlayArea.FreeMap(screenWidth, screenHeight, safeArea, point);
            MapPlayArea.OpeningFrame(aspect, screenWidth, screenHeight, free, out center, out size);
            size = MapViewMath.ClampSize(size, MapFrames.MinimumOrthographicSize(aspect), MaxSize(MapScope.Turkey, aspect));
            center = MapPlayArea.Clamp(center, size, aspect);
        }

        /// <summary>
        /// Where the camera may travel in <paramref name="scope"/>: <see cref="PresentationTravel"/>, except around
        /// Türkiye, the one open region in v2.0, where it is the play area (<see cref="MapPlayArea"/>, owner 21 Dec).
        /// </summary>
        void Travel(MapScope scope, float size, out Vector2 travelMin, out Vector2 travelMax)
        {
            TravelFor(scope, size, Screen.width, Screen.height, Screen.safeArea, _worldMin, _worldMax, out travelMin, out travelMax);
        }

        /// <summary><see cref="Travel"/> for any screen (pure).</summary>
        public static void TravelFor(
            MapScope scope,
            float orthographicSize,
            float screenWidth,
            float screenHeight,
            Rect safeArea,
            Vector2 worldMin,
            Vector2 worldMax,
            out Vector2 travelMin,
            out Vector2 travelMax)
        {
            if (scope == MapScope.Turkey)
            {
                MapPlayArea.Bounds(out travelMin, out travelMax);
                return;
            }

            PresentationTravel(scope, orthographicSize, screenWidth, screenHeight, safeArea, worldMin, worldMax, out travelMin, out travelMax);
        }

        /// <summary>The farthest zoom in <paramref name="scope"/>: the play area's around Türkiye, the world's elsewhere.</summary>
        public static float MaxSize(MapScope scope, float aspect)
        {
            return scope == MapScope.Turkey ? MapPlayArea.MaximumOrthographicSize(aspect) : MapFrames.MaximumOrthographicSize(aspect);
        }

        void CacheBounds()
        {
            // Travel limits match the World presentation frame. World() stays the full
            // geographic span used by the meshes, so Antarctica remains in the data
            // and outside the camera.
            MapFrames.WorldPresentation(out _worldMin, out _worldMax);
            MapFrames.Turkey(out _turkeyMin, out _turkeyMax);
        }

        /// <summary>
        /// Keeps the Türkiye orthographic size and moves the camera west only as far as
        /// needed so a city marker is not drawn on a rail button. World framing is unchanged.
        /// The rail panel itself does not receive touches; the buttons do.
        /// </summary>
        internal const float CityClearancePixels = 18f;

        internal static Vector2 CenterClearOfRail(
            Vector2 fittedCenter,
            float orthographicSize,
            float screenWidth,
            float screenHeight,
            Rect safeArea)
        {
            if (screenWidth < 1f || screenHeight < 1f || orthographicSize < 0.0001f)
                return fittedCenter;

            var safe = safeArea.width < 1f || safeArea.height < 1f
                ? new Rect(0f, 0f, screenWidth, screenHeight)
                : safeArea;
            var buttons = RailButtons(screenWidth, screenHeight, safe);
            var units = MapMarkerLod.UnitsPerPixel(orthographicSize, screenHeight);
            var shift = 0f;
            for (var c = 0; c < MapCities.All.Length; c++)
            {
                var city = MapCities.All[c];
                var world = MapProjection.Project(city.Latitude, city.Longitude);
                var screen = MapMarkerLod.ToScreen(world, fittedCenter, units, screenWidth, screenHeight);
                for (var b = 0; b < buttons.Length; b++)
                {
                    var button = buttons[b];
                    if (screen.y < button.yMin - CityClearancePixels || screen.y > button.yMax + CityClearancePixels)
                        continue;

                    var deficit = button.xMax + CityClearancePixels - screen.x;
                    if (deficit > shift)
                        shift = deficit;
                }
            }

            if (shift <= 0f)
                return fittedCenter;

            return new Vector2(fittedCenter.x - shift * units, fittedCenter.y);
        }

        internal static Rect[] RailButtons(float screenWidth, float screenHeight, Rect safeArea)
        {
            var safe = safeArea.width < 1f || safeArea.height < 1f
                ? new Rect(0f, 0f, screenWidth, screenHeight)
                : safeArea;
            var metrics = MapHudLayout.Evaluate(screenWidth, screenHeight, safe, true);
            var scale = metrics.CanvasScale < 0.0001f ? 1f : metrics.CanvasScale;
            var railX = safe.xMin;
            var railY = safe.yMin + metrics.Gap * scale;
            var railWidth = metrics.RailWidth * scale;
            var railHeight = safe.height - (metrics.TopBarHeight + metrics.Gap) * scale;
            var pad = metrics.RailPadding * scale;
            var height = metrics.RailButtonHeight * scale;
            var spacing = metrics.RailSpacing * scale;
            var rects = new Rect[MapHudLayout.RailButtonCount];
            var top = railY + railHeight - pad;
            var x = railX + pad;
            var width = railWidth - pad * 2f;
            for (var i = 0; i < rects.Length; i++)
            {
                top -= height;
                rects[i] = new Rect(x, top, width, height);
                top -= spacing;
            }

            return rects;
        }

        float Aspect()
        {
            var aspect = _camera != null ? _camera.aspect : 0f;
            if (aspect < 0.05f)
                aspect = 16f / 9f;
            return aspect;
        }
    }
}
